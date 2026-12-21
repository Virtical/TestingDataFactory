using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using System.Reflection;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.Core.Specifications;
using ParseResult = System.CommandLine.ParseResult;

namespace TestingDataFactory.CLI.Parsing;

internal sealed class CliRootCommandFactory(IEnumerable<ICliCommand> commands, CommonCliOptions options)
{
    public RootCommand Create()
    {
        var root = new RootCommand("DataForge — генерация и проверка синтетических тестовых данных.");
        root.Options.OfType<HelpOption>().Single().Description = "Показать справку по команде.";
        root.Options.OfType<VersionOption>().Single().Action = new VersionAction();
        root.Options.Add(options.Verbose);
        root.Options.Add(options.Config);
        foreach (var definition in commands)
        {
            var command = definition.Create();
            command.Validators.Add(result =>
            {
                foreach (var argument in command.Arguments)
                foreach (var token in result.GetResult(argument)?.Tokens ?? [])
                    if (token.Value.StartsWith("--", StringComparison.Ordinal))
                        result.AddError($"Нераспознанный параметр '{token.Value}'. Для пути с таким именем используйте префикс './'.");
            });
            root.Subcommands.Add(command);
        }
        foreach (var option in root.Options.Concat(root.Subcommands.SelectMany(command => command.Options)))
            if (!option.ValueType.IsArray) CliOptions.RejectDuplicates(option);
        root.SetAction(result =>
        {
            result.InvocationConfiguration.Error.WriteLine("Укажите команду. Справка: dataforge --help.");
            return ExitCodes.InvalidInput;
        });
        return root;
    }

    private sealed class VersionAction : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult)
        {
            var version = typeof(CliApplication).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion.Split('+')[0] ?? "неизвестна";
            parseResult.InvocationConfiguration.Output.WriteLine($"DataForge {version}");
            parseResult.InvocationConfiguration.Output.WriteLine(
                $"Поддерживаемые версии spec_version: {string.Join(", ", SpecificationFormat.SupportedVersions)}");
            return ExitCodes.Success;
        }
    }
}
