using System.CommandLine;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Parsing;
using TestingDataFactory.CLI.Presentation;

namespace TestingDataFactory.CLI.Commands.Generate;

internal sealed class GenerateCommandDefinition(ICommandHandler<GenerateRequest, GenerateResult> handler,
    GenerateResultWriter writer) : ICliCommand
{
    public Command Create()
    {
        var command = new Command("generate", "Создать данные CSV/JSON по YAML-спецификации.");
        var specification = CliOptions.Specification(required: false);
        command.Arguments.Add(specification);
        CliOptions.AddGenerationOptions(command, "--out");
        CliOptions.AddForce(command);
        command.SetAction(async (parsed, token) => writer.Write(await handler.HandleAsync(
            new GenerateRequest(parsed.GetValue(specification), GenerationArguments.Read(parsed),
                parsed.GetValue<string?>("--out"), parsed.GetValue<bool>("--force")), token)));
        return command;
    }
}
