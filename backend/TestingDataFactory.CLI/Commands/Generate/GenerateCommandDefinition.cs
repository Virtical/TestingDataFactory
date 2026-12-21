using System.CommandLine;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Parsing;

namespace TestingDataFactory.CLI.Commands.Generate;

internal sealed class GenerateCommandDefinition : ICliCommand
{
    public Command Create()
    {
        var command = new Command("generate", "Создать данные по YAML-спецификации (обработчик пока не реализован).");
        command.Arguments.Add(CliOptions.Specification(required: false));
        CliOptions.AddGenerationOptions(command, "--out");
        CliOptions.AddForce(command);
        PendingCommand.Configure(command);
        return command;
    }
}
