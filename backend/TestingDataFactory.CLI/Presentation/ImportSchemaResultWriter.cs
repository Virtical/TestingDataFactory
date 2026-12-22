using TestingDataFactory.CLI.Commands.ImportSchema;

namespace TestingDataFactory.CLI.Presentation;

internal sealed class ImportSchemaResultWriter(CliEnvironment environment)
{
    public int Write(ImportSchemaResult result)
    {
        foreach (var warning in result.Specification.Warnings) environment.Error.WriteLine($"Предупреждение: {warning}");
        if (!result.Specification.IsSuccess)
        {
            SpecificationDiagnostics.Write(environment.Error, result.Schema, result.Specification.Diagnostics);
            return ExitCodes.InvalidInput;
        }
        environment.Output.WriteLine($"Спецификация схемы '{result.Schema}' сохранена: {result.OutputFile}");
        return ExitCodes.Success;
    }
}
