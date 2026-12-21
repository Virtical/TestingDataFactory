using TestingDataFactory.Core.Specifications.Parsing;
using TestingDataFactory.Core.Specifications.Model;
using TestingDataFactory.Core.Specifications.Diagnostics;
using TestingDataFactory.Core.Generation;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace TestingDataFactory.Core.Specifications;

/// <summary>Разбирает YAML-спецификацию и возвращает модель или диагностику.</summary>
public sealed class SpecificationParser
{
    private readonly YamlSpecificationParser parser;

    public SpecificationParser() : this(null) { }

    internal SpecificationParser(ISpecificationDictionaryRegistry? dictionaryRegistry) =>
        parser = new YamlSpecificationParser(dictionaryRegistry);

    /// <summary>Разбирает спецификацию, включая раздел параметров генерации.</summary>
    public ParseResult Parse(string yaml) => parser.ParseForValidation(yaml);

    /// <summary>Проверяет связи и правила; при наличии переопределений проверяет параметры запуска.</summary>
    public ValidationResult Validate(ParsedSpecification specification, GenerationOverrides? overrides = null) =>
        ValidateCore(specification, overrides, validateGenerationOptions: overrides is not null);

    /// <summary>Проверяет связи, правила и параметры запуска из YAML с учётом переданных переопределений.</summary>
    public ValidationResult ValidateGenerationOptions(ParsedSpecification specification, GenerationOverrides? overrides = null) =>
        ValidateCore(specification, overrides, validateGenerationOptions: true);

    private ValidationResult ValidateCore(ParsedSpecification specification, GenerationOverrides? overrides, bool validateGenerationOptions)
    {
        ArgumentNullException.ThrowIfNull(specification);
        if (overrides?.Locale is { } locale)
        {
            // Повторная подготовка сохраняет происхождение локали: поле -> тип -> документ.
            // Замена уже унаследованных значений в готовой модели потеряла бы этот приоритет.
            var reparsed = parser.ParseForValidation(specification.Source, locale);
            if (!reparsed.IsSuccess) return new(null, null, reparsed.Diagnostics);
            specification = reparsed.Specification!;
        }
        var result = parser.Finish(specification.Prepared, Array.Empty<SpecificationDiagnostic>(),
            validateGenerationReferences: validateGenerationOptions && overrides is null);
        if (!result.IsSuccess) return new(null, null, result.Diagnostics);
        if (!validateGenerationOptions) return new(result.Specification, null, Array.Empty<SpecificationDiagnostic>());

        var resolved = result.Specification!;
        var options = resolved.Generation;
        if (overrides is not null || options is null)
        {
            var merged = GenerationOptionsMerger.Apply(resolved, overrides ?? new GenerationOverrides());
            if (!merged.IsSuccess) return new(null, null, merged.Diagnostics);
            options = merged.Options!;
        }
        var errors = ValidateUniqueCapacity(resolved, options);
        return errors.Count == 0
            ? new(resolved, options, errors.AsReadOnly())
            : new(null, null, errors.AsReadOnly());
    }

    /// <summary>Проверяет спецификацию и параметры запуска на совместимость с генератором без создания строк.</summary>
    public ValidationResult ValidateGeneration(ParsedSpecification specification, GenerationOverrides? overrides = null)
    {
        var validation = ValidateGenerationOptions(specification, overrides);
        if (!validation.IsSuccess) return validation;
        var errors = TableGenerator.Check(validation.Specification!, validation.Options!);
        return errors.Count == 0 ? validation : new(null, null, errors.AsReadOnly());
    }

    /// <summary>Проверяет спецификацию и подготавливает поток строк таблиц.</summary>
    public GenerationResult Generate(ParsedSpecification specification, GenerationOverrides? overrides = null)
    {
        var validation = ValidateGeneration(specification, overrides);
        if (!validation.IsSuccess) return new(null, null, validation.Diagnostics);
        var seed = validation.Options!.Seed ?? BinaryPrimitives.ReadInt32LittleEndian(RandomNumberGenerator.GetBytes(sizeof(int)));
        var options = validation.Options with { Seed = seed, Output = validation.Options.Output ?? new CsvOutput() };
        var columns = validation.Specification!.TableOrder.ToDictionary(name => name,
            name => (IReadOnlyList<string>)Array.AsReadOnly(validation.Specification.Tables[name].Fields.Keys.ToArray()), StringComparer.Ordinal);
        return new GenerationResult(options, TableGenerator.Generate(validation.Specification, options), Array.Empty<SpecificationDiagnostic>())
        {
            Columns = columns.Count == 1 ? columns.Values.Single() : null,
            TableColumns = new System.Collections.ObjectModel.ReadOnlyDictionary<string, IReadOnlyList<string>>(columns)
        };
    }

    private static List<SpecificationDiagnostic> ValidateUniqueCapacity(Specification specification, GenerationOptions options)
    {
        var errors = new List<SpecificationDiagnostic>();
        if (options.Mode != GenerationMode.Valid) return errors;
        foreach (var (tableName, count) in options.Rows)
        {
            if (count <= 0 || !specification.Tables.TryGetValue(tableName, out var table)) continue;
            foreach (var (fieldName, field) in table.Fields)
            {
                if (!field.Unique || field.Type != FieldType.Integer || field.Min is not { } min || field.Max is not { } max ||
                    field.NullRate is > 0 || field.ValueSource is not FieldValueSource.ByType) continue;
                // Avoid overflowing decimal when the interval reaches the numeric limit.
                var insufficient = min > decimal.MaxValue - (count - 1) || min + (count - 1) > max;
                if (insufficient)
                {
                    var path = "$.tables['" + tableName.Replace("'", "\\'") + "'].fields['" + fieldName.Replace("'", "\\'") + "']";
                    errors.Add(new("INSUFFICIENT_UNIQUE_VALUES", "Число строк превышает количество уникальных целых значений в диапазоне поля.", path));
                }
            }
        }
        return errors;
    }

    internal SpecificationParseResult Parse(string yaml, SpecificationParsePurpose purpose) => parser.Parse(yaml, purpose);
}
