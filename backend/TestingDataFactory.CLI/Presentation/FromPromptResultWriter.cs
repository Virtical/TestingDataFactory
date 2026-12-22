using TestingDataFactory.CLI.Commands.FromPrompt;

namespace TestingDataFactory.CLI.Presentation;

internal sealed class RemoteModelNotice(CliEnvironment environment) : IRemoteModelNotice
{
    public void Write() => environment.Error.WriteLine("Предупреждение: текст описания будет отправлен внешнему сервису ИИ.");
}

internal sealed class FromPromptResultWriter(CliEnvironment environment, GenerateResultWriter dataWriter)
{
    public int Write(FromPromptResult result)
    {
        if (result.SpecificationFile is not null) environment.Output.WriteLine($"Спецификация сохранена: {result.SpecificationFile}");
        if (result.Error is not null) environment.Error.WriteLine(result.Error);
        if (result.Data is not null) dataWriter.Write(result.Data);
        return result.ExitCode;
    }
}
