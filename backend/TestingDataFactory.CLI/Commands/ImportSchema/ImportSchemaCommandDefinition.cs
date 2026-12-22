using System.CommandLine;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Parsing;

namespace TestingDataFactory.CLI.Commands.ImportSchema;

internal sealed class ImportSchemaCommandDefinition : ICliCommand
{
    public Command Create()
    {
        var command = new Command("import-schema", "Создать YAML из схемы PostgreSQL (обработчик пока не реализован).");
        var connection = CliOptions.Value("--connection", "Имя профиля подключения из настроек; не строка подключения.");
        command.Validators.Add(result =>
        {
            if (string.IsNullOrWhiteSpace(result.GetValue(connection)))
                result.AddError("Обязательный параметр --connection не указан.");
        });
        command.Options.Add(connection);
        command.Options.Add(CliOptions.Value("--schema", "Схема PostgreSQL; по умолчанию public."));
        command.Options.Add(CliOptions.Value("--out", "Файл YAML; по умолчанию specification.yaml."));
        CliOptions.AddForce(command);
        PendingCommand.Configure(command);
        return command;
    }
}
