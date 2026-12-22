namespace TestingDataFactory.Core.SchemaImport;

public sealed record DatabaseColumn(string Name, string TypeSchema, string Type, bool NotNull, int? MaxLength = null, int? Scale = null, int? Precision = null);
public sealed record DatabaseConstraint(string Name, string Kind, IReadOnlyList<string> Columns,
    string? ReferencedSchema, string? ReferencedTable, IReadOnlyList<string> ReferencedColumns, bool Conditional = false);
public sealed record DatabaseTable(string Name, IReadOnlyList<DatabaseColumn> Columns, IReadOnlyList<DatabaseConstraint> Constraints);
public sealed record DatabaseSchema(string Name, IReadOnlyList<DatabaseTable> Tables);
