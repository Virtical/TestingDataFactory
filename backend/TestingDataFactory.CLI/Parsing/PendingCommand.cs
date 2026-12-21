using System.CommandLine;

namespace TestingDataFactory.CLI.Parsing;

internal static class PendingCommand
{
    public static void Configure(Command command) => command.SetAction(result =>
    {
        result.InvocationConfiguration.Error.WriteLine(
            $"Команда '{command.Name}' пока не реализована. Доступна справка --help.");
        return ExitCodes.Failure;
    });
}
