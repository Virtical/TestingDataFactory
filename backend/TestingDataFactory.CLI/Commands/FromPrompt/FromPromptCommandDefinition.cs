using System.CommandLine;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Parsing;

namespace TestingDataFactory.CLI.Commands.FromPrompt;

internal sealed class FromPromptCommandDefinition : ICliCommand
{
    public Command Create()
    {
        var command = new Command("from-prompt", "Создать YAML через ИИ-модель (обработчик пока не реализован).");
        command.Arguments.Add(new Argument<string>("описание") { Description = "Текстовое описание данных." });
        command.Options.Add(CliOptions.Value("--out", "Файл YAML; по умолчанию specification.yaml."));
        command.Options.Add(CliOptions.Choice("--ai", "Профиль ИИ-модели.", "remote", "local"));
        command.Options.Add(new Option<bool>("--generate") { Description = "Также сгенерировать данные по созданному YAML." });
        CliOptions.AddGenerationOptions(command, "--data-out");
        CliOptions.AddForce(command);
        PendingCommand.Configure(command);
        return command;
    }
}
