using TestingDataFactory.Core.SchemaImport;

namespace TestingDataFactory.CLI.Abstractions;

internal interface IDatabaseSchemaReader
{
    Task<DatabaseSchema> ReadAsync(string connectionProfile, string schema, CancellationToken cancellationToken);
}
