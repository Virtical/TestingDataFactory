using System.CommandLine;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Parsing;
using TestingDataFactory.CLI.Presentation;

namespace TestingDataFactory.CLI.Commands.Check;

internal sealed class CheckCommandDefinition(ICommandHandler<CheckRequest, CheckResult> handler,
    CheckResultWriter writer) : ICliCommand
{
    public Command Create()
    {
        var specification = CliOptions.Specification(required: false);
        var command = new Command("check", "Проверить спецификацию и параметры generation без создания данных.");
        command.Arguments.Add(specification);
        command.SetAction(async (parsed, token) =>
            writer.Write(await handler.HandleAsync(new CheckRequest(parsed.GetValue(specification)), token)));
        return command;
    }
}
