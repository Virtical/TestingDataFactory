using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Infrastructure;
using TestingDataFactory.Core.SchemaImport;

namespace TestingDataFactory.CLI.Commands.ImportSchema;

internal sealed record ImportSchemaRequest(string ConnectionProfile, string Schema, string OutputFile, bool Force);
internal sealed record ImportSchemaResult(string Schema, string? OutputFile, SchemaImportResult Specification);

internal sealed class ImportSchemaHandler(IDatabaseSchemaReader reader, PostgresSpecificationImporter importer,
    AtomicTextFileWriter writer) : ICommandHandler<ImportSchemaRequest, ImportSchemaResult>
{
    public async Task<ImportSchemaResult> HandleAsync(ImportSchemaRequest request, CancellationToken token)
    {
        var metadata = await reader.ReadAsync(request.ConnectionProfile, request.Schema, token);
        token.ThrowIfCancellationRequested();
        var specification = importer.Import(metadata);
        if (!specification.IsSuccess) return new(request.Schema, null, specification);
        token.ThrowIfCancellationRequested();
        var path = await writer.WriteAsync(request.OutputFile, specification.Yaml!, request.Force, token);
        return new(request.Schema, path, specification);
    }
}
