using System.CommandLine;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Parsing;
using TestingDataFactory.CLI.Infrastructure;
using TestingDataFactory.CLI.Presentation;
using System.CommandLine.Parsing;

namespace TestingDataFactory.CLI.Commands.FromPrompt;

internal sealed class FromPromptCommandDefinition(ICommandHandler<FromPromptRequest, FromPromptResult> handler,
    FromPromptResultWriter writer) : ICliCommand
{
    public Command Create()
    {
        var command = new Command("from-prompt", "Создать и проверить YAML через удалённую или локальную ИИ-модель.");
        var prompt = new Argument<string>("описание") { Description = "Текстовое описание данных." };
        command.Arguments.Add(prompt);
        command.Options.Add(CliOptions.Value("--out", "Файл YAML; по умолчанию specification.yaml."));
        command.Options.Add(CliOptions.Choice("--ai", "Профиль ИИ-модели.", "remote", "local"));
        command.Options.Add(new Option<bool>("--generate") { Description = "Также сгенерировать данные по созданному YAML." });
        var optionCount = command.Options.Count;
        CliOptions.AddGenerationOptions(command, "--data-out");
        var generationOptions = command.Options.Skip(optionCount).ToArray();
        CliOptions.AddForce(command);
        command.SetAction(async (parsed, token) =>
        {
            var generate = parsed.GetValue<bool>("--generate");
            if (!generate && generationOptions.Any(option => parsed.GetResult(option) is OptionResult { Implicit: false }))
                throw new CliInputException("--generate", "Параметры генерации данных требуют --generate.");
            return writer.Write(await handler.HandleAsync(new FromPromptRequest(parsed.GetValue(prompt)!, parsed.GetValue<string?>("--ai"),
                parsed.GetValue<string?>("--out") ?? "specification.yaml", parsed.GetValue<bool>("--force"),
                generate ? GenerationArguments.Read(parsed) : null, parsed.GetValue<string?>("--data-out")), token));
        });
        return command;
    }
}
