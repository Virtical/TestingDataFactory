using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Infrastructure;
using TestingDataFactory.Core.Specifications;
using TestingDataFactory.Core.Specifications.Model;

namespace TestingDataFactory.CLI.Commands.Generate;

internal sealed class GenerateHandler(SpecificationReader reader, SpecificationParser parser, DatasetFileWriter writer)
    : ICommandHandler<GenerateRequest, GenerateResult>
{
    public async Task<GenerateResult> HandleAsync(GenerateRequest request, CancellationToken cancellationToken)
    {
        var source = await reader.ReadAsync(request.SpecificationPath, cancellationToken);
        var parsed = parser.Parse(source.Yaml);
        if (!parsed.IsSuccess) return new(source.Path, source.AutomaticallySelected, null, [], parsed.Diagnostics);
        var parameters = request.Parameters;
        if (parameters.Locale is not null)
            throw new CliInputException("--locale", "Переопределение локали пока не поддерживается ядром. Задайте locale в YAML.");
        var originalOutput = parsed.Specification!.Generation?.Output;
        var format = parameters.Format ?? (originalOutput switch { JsonOutput => "json", SqlOutput => "sql", _ => "csv" });
        if (format != "csv" && parameters.Delimiter is not null)
            throw new CliInputException("--delimiter", "Параметр допустим только для CSV.");
        if (format != "sql" && (parameters.Dialect is not null || parameters.Style is not null))
            throw new CliInputException("--dialect/--style", "Параметры допустимы только для SQL.");
        if (format == "sql")
            throw new CliInputException("--format", "SQL-экспорт пока не реализован. Выберите csv или json.");
        GenerationOutput output = format == "json" ? new JsonOutput()
            : new CsvOutput(parameters.Delimiter ?? (originalOutput as CsvOutput)?.Delimiter ?? ',');
        var rows = new Dictionary<string, int>(parameters.Rows, StringComparer.Ordinal);
        var overrides = new GenerationOverrides(parameters.Seed, rows, parameters.Mode, output);
        var validation = parser.ValidateGenerationOptions(parsed.Specification!, overrides);
        if (!validation.IsSuccess) return new(source.Path, source.AutomaticallySelected, null, [], validation.Diagnostics);
        foreach (var (name, table) in validation.Specification!.Tables)
            if (!validation.Options!.Rows.ContainsKey(name) && table.Fields.Values.All(field => field.Reference is null))
                rows[name] = 100;
        var generated = parser.Generate(parsed.Specification!, overrides);
        if (!generated.IsSuccess) return new(source.Path, source.AutomaticallySelected, null, [], generated.Diagnostics);
        var files = await writer.WriteAsync(generated, format, request.OutputDirectory, request.Force, source.Path, cancellationToken);
        return new(source.Path, source.AutomaticallySelected, generated.Seed, files, []);
    }
}
