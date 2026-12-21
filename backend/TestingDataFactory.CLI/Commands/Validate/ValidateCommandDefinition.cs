using System.CommandLine;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Parsing;

namespace TestingDataFactory.CLI.Commands.Validate;

internal sealed class ValidateCommandDefinition : ICliCommand
{
    public Command Create()
    {
        var command = new Command("validate", "Проверить данные CSV/JSON (обработчик пока не реализован).");
        command.Arguments.Add(CliOptions.Specification(required: true));
        command.Arguments.Add(new Argument<string>("данные") { Description = "Файл JSON/CSV или каталог CSV." });
        command.Options.Add(CliOptions.Value("--report", "Сохранить JSON-отчёт в файл."));
        command.Options.Add(CliOptions.Value("--delimiter", "Разделитель входного CSV; по умолчанию запятая."));
        command.Options.Add(new Option<bool>("--strict") { Description = "Считать предупреждения ошибками." });
        CliOptions.AddForce(command);
        PendingCommand.Configure(command);
        return command;
    }
}
