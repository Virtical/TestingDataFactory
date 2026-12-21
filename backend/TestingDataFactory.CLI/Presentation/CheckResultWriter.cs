using TestingDataFactory.CLI.Commands.Check;

namespace TestingDataFactory.CLI.Presentation;

internal sealed class CheckResultWriter(CliEnvironment environment)
{
    public int Write(CheckResult result)
    {
        if (result.AutomaticallySelected)
            environment.Error.WriteLine($"Выбрана спецификация: {result.Path}");
        if (!result.IsSuccess)
        {
            SpecificationDiagnostics.Write(environment.Error, result.Path, result.Diagnostics);
            return ExitCodes.InvalidInput;
        }
        environment.Output.WriteLine($"Спецификация корректна: {result.Path}");
        return ExitCodes.Success;
    }
}
