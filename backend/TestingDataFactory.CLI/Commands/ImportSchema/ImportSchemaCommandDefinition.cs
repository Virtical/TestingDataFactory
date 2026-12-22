using System.CommandLine;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Parsing;
using TestingDataFactory.CLI.Presentation;

namespace TestingDataFactory.CLI.Commands.ImportSchema;

internal sealed class ImportSchemaCommandDefinition(ICommandHandler<ImportSchemaRequest, ImportSchemaResult> handler,
    ImportSchemaResultWriter writer) : ICliCommand
{
    public Command Create()
    {
        var command = new Command("import-schema", "Создать YAML из метаданных схемы PostgreSQL.");
        var connection = CliOptions.Value("--connection", "Имя профиля подключения из настроек; не строка подключения.");
        command.Validators.Add(result =>
        {
            if (string.IsNullOrWhiteSpace(result.GetValue(connection)))
                result.AddError("Обязательный параметр --connection не указан.");
        });
        command.Options.Add(connection);
        var schema = CliOptions.Value("--schema", "Схема PostgreSQL; по умолчанию public.");
        var output = CliOptions.Value("--out", "Файл YAML; по умолчанию specification.yaml.");
        command.Options.Add(schema);
        command.Options.Add(output);
        CliOptions.AddForce(command);
        command.SetAction(async (parsed, token) => writer.Write(await handler.HandleAsync(
            new ImportSchemaRequest(parsed.GetValue(connection)!, parsed.GetValue(schema) ?? "public",
                parsed.GetValue(output) ?? "specification.yaml", parsed.GetValue<bool>("--force")), token)));
        return command;
    }
}
