using System.Globalization;
using TestingDataFactory.Core.Specifications;
using TestingDataFactory.Core.Specifications.Diagnostics;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace TestingDataFactory.Core.SchemaImport;

public sealed record SchemaImportResult(string? Yaml, IReadOnlyList<string> Warnings,
    IReadOnlyList<SpecificationDiagnostic> Diagnostics)
{
    public bool IsSuccess => Yaml is not null && Diagnostics.Count == 0;
}

/// <summary>Преобразует метаданные PostgreSQL в спецификацию без подключения к БД.</summary>
public sealed class PostgresSpecificationImporter
{
    public SchemaImportResult Import(DatabaseSchema schema)
    {
        ArgumentNullException.ThrowIfNull(schema);
        var warnings = new List<string>();
        var diagnostics = new List<SpecificationDiagnostic>();
        var tables = new YamlMappingNode();
        if (schema.Tables.Count == 0)
            diagnostics.Add(new("EMPTY_DATABASE_SCHEMA", "Схема не найдена или не содержит таблиц.", "$"));
        foreach (var table in schema.Tables)
        {
            var path = "$.tables['" + table.Name.Replace("'", "\\'") + "']";
            if (table.Columns.Count == 0)
                diagnostics.Add(new("EMPTY_DATABASE_TABLE", "Таблица не содержит столбцов.", path));
            var usable = new List<DatabaseConstraint>();
            foreach (var constraint in table.Constraints)
            {
                if (constraint.Kind is not ("p" or "u" or "f") || constraint.Conditional || constraint.Columns.Count != 1)
                {
                    diagnostics.Add(new("UNSUPPORTED_DATABASE_CONSTRAINT",
                        $"Ограничение '{constraint.Name}': составные, условные или вычисляемые ключи не поддерживаются.", path));
                    continue;
                }
                if (!table.Columns.Any(column => column.Name == constraint.Columns[0]))
                {
                    diagnostics.Add(new("INVALID_DATABASE_CONSTRAINT", $"Столбец ограничения '{constraint.Name}' не найден.", path));
                    continue;
                }
                if (constraint.Kind == "f" && (constraint.ReferencedSchema != schema.Name || constraint.ReferencedColumns.Count != 1 ||
                    constraint.ReferencedTable is null || constraint.ReferencedTable.Contains('.') || constraint.ReferencedColumns[0].Contains('.')))
                {
                    diagnostics.Add(new("UNSUPPORTED_DATABASE_REFERENCE",
                        $"Внешний ключ '{constraint.Name}': ссылка за пределы схемы, составной ключ или имя с точкой не представимы в ref.", path));
                    continue;
                }
                usable.Add(constraint);
            }
            var fields = new YamlMappingNode();
            foreach (var column in table.Columns)
            {
                var constraints = usable.Where(constraint => constraint.Columns[0] == column.Name).ToArray();
                var references = constraints.Where(constraint => constraint.Kind == "f").ToArray();
                if (references.Length > 1)
                    diagnostics.Add(new("MULTIPLE_DATABASE_REFERENCES", "Несколько внешних ключей одного столбца не представимы в ref.", path));
                var field = new YamlMappingNode();
                if (references.FirstOrDefault() is { } reference)
                {
                    field.Add("ref", Text(reference.ReferencedTable + "." + reference.ReferencedColumns[0]));
                    var ownType = new YamlMappingNode();
                    var typeWarnings = new List<string>();
                    SetType(ownType, column, table.Name, typeWarnings);
                    foreach (var (key, value) in ownType.Children)
                        if (((YamlScalarNode)key).Value != "type") field.Add(key, value);
                    if (typeWarnings.Count > 0)
                        warnings.Add($"{table.Name}.{column.Name}: тип {column.TypeSchema}.{column.Type} не поддерживается, тип поля определяется целью ref.");
                }
                else SetType(field, column, table.Name, warnings);
                field.Add("null_rate", new YamlScalarNode(column.NotNull ? "0" : "0.1"));
                if (constraints.Any(constraint => constraint.Kind == "p")) field.Add("primary", new YamlScalarNode("true"));
                if (constraints.Any(constraint => constraint.Kind == "u")) field.Add("unique", new YamlScalarNode("true"));
                fields.Add(Text(column.Name), field);
            }
            tables.Add(Text(table.Name), new YamlMappingNode { { "fields", fields } });
        }
        if (diagnostics.Count > 0) return new(null, warnings.AsReadOnly(), diagnostics.AsReadOnly());
        var root = new YamlMappingNode
        {
            { "spec_version", Text(SpecificationFormat.CurrentVersion) },
            { "tables", tables }
        };
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        new YamlStream(new YamlDocument(root)).Save(writer, assignAnchors: false);
        var yaml = writer.ToString();
        var parser = new SpecificationParser();
        var parsed = parser.Parse(yaml);
        var errors = parsed.IsSuccess ? parser.Validate(parsed.Specification!).Diagnostics : parsed.Diagnostics;
        return new(errors.Count == 0 ? yaml : null, warnings.AsReadOnly(), errors);
    }

    private static void SetType(YamlMappingNode field, DatabaseColumn column, string table, List<string> warnings)
    {
        var type = column.TypeSchema == "pg_catalog" ? column.Type switch
        {
            "int2" or "int4" or "int8" => "integer",
            "numeric" when (column.Scale is null or >= 0 and <= 28) && (column.Precision is null or > 0 and <= 28) => "decimal",
            "float4" or "float8" or "money" => "decimal",
            "text" or "varchar" or "bpchar" or "name" or "char" => "string",
            "bool" => "boolean", "uuid" => "uuid", "date" => "date",
            "timestamp" or "timestamptz" => "datetime", "time" or "timetz" => "time",
            _ => null
        } : null;
        if (type is null)
        {
            type = "string";
            warnings.Add($"{table}.{column.Name}: тип {column.TypeSchema}.{column.Type} не поддерживается, использован string.");
        }
        field.Add("type", Text(type));
        if (type == "decimal" && column.Type == "numeric" && column.Scale is { } scale)
            field.Add("scale", new YamlScalarNode(scale.ToString(CultureInfo.InvariantCulture)));
        if (type == "decimal" && column.Type == "numeric" && column.Precision is { } precision)
        {
            var coefficient = 1m;
            for (var i = 0; i < precision; i++) coefficient *= 10m;
            var divisor = 1m;
            for (var i = 0; i < (column.Scale ?? 0); i++) divisor *= 10m;
            var maximum = (coefficient - 1m) / divisor;
            field.Add("min", new YamlScalarNode((-maximum).ToString(CultureInfo.InvariantCulture)));
            field.Add("max", new YamlScalarNode(maximum.ToString(CultureInfo.InvariantCulture)));
        }
        if (type == "string" && column.MaxLength is >= 0)
        {
            field.Add("max_length", new YamlScalarNode(column.MaxLength.Value.ToString(CultureInfo.InvariantCulture)));
            if (column.Type == "bpchar") field.Add("min_length", new YamlScalarNode(column.MaxLength.Value.ToString(CultureInfo.InvariantCulture)));
        }
        (string Min, string Max)? bounds = column.TypeSchema == "pg_catalog" ? column.Type switch
        {
            "int2" => ("-32768", "32767"), "int4" => ("-2147483648", "2147483647"),
            "int8" => ("-9223372036854775808", "9223372036854775807"), _ => null
        } : null;
        if (bounds is { } range)
        {
            field.Add("min", new YamlScalarNode(range.Min));
            field.Add("max", new YamlScalarNode(range.Max));
        }
    }

    private static YamlScalarNode Text(string text) => new(text) { Style = ScalarStyle.DoubleQuoted };
}
