using TestingDataFactory.CLI.Commands.Generate;

namespace TestingDataFactory.CLI.Presentation;

internal sealed class GenerateResultWriter(CliEnvironment environment)
{
    public int Write(GenerateResult result)
    {
        if (result.AutomaticallySelected) environment.Error.WriteLine($"Выбрана спецификация: {result.Path}");
        if (result.Diagnostics.Count > 0)
        {
            SpecificationDiagnostics.Write(environment.Error, result.Path, result.Diagnostics);
            return ExitCodes.InvalidInput;
        }
        environment.Output.WriteLine($"Данные созданы. Seed: {result.Seed}");
        foreach (var file in result.Files) environment.Output.WriteLine(file);
        return ExitCodes.Success;
    }
}
