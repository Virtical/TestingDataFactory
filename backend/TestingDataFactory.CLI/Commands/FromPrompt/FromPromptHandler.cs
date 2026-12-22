using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Commands.Generate;
using TestingDataFactory.CLI.Infrastructure;
using TestingDataFactory.CLI.Configuration;
using TestingDataFactory.SpecificationGeneration;
using TestingDataFactory.SpecificationGeneration.Model;

namespace TestingDataFactory.CLI.Commands.FromPrompt;

internal sealed class FromPromptHandler(PromptModelSettingsResolver settingsResolver, IPromptSpecificationGenerator generator,
    AtomicTextFileWriter writer, ICommandHandler<GenerateRequest, GenerateResult> dataGenerator, IRemoteModelNotice notice,
    CliConfiguration configuration)
    : ICommandHandler<FromPromptRequest, FromPromptResult>
{
    public async Task<FromPromptResult> HandleAsync(FromPromptRequest request, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt)) throw new CliInputException("описание", "Описание не может быть пустым.");
        var path = writer.Resolve(request.OutputFile);
        if (string.Equals(path, configuration.SourcePath, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new CliInputException("--out", "Нельзя заменить входной файл настроек спецификацией.");
        writer.EnsureCanWrite(path, request.Force);
        var settings = settingsResolver.Resolve(request.Provider);
        if (!settings.Local && settings.WarnOnRemote) notice.Write();
        SpecificationGenerationResult generated;
        try { generated = await generator.GenerateAsync(request.Prompt, settings, token); }
        catch (TransientModelException) { return new(null, "Модель недоступна или превышено время ожидания. Повторите запрос позже.", ExitCodes.Failure); }
        if (generated is SpecificationGenerationResult.Failed failure) return new(null, failure.Message, ExitCodes.Failure);
        path = await writer.WriteAsync(path, ((SpecificationGenerationResult.Succeeded)generated).Yaml, request.Force, token);
        if (request.Generation is null) return new(path, null, ExitCodes.Success);
        try
        {
            var data = await dataGenerator.HandleAsync(new GenerateRequest(path, request.Generation, request.DataDirectory, request.Force), token);
            return new(path, null, data.Diagnostics.Count == 0 ? ExitCodes.Success : ExitCodes.InvalidInput, data);
        }
        catch (CliInputException exception) { return new(path, $"{exception.Path}: {exception.Message}", ExitCodes.InvalidInput); }
        catch (CliOutputException exception) { return new(path, $"{exception.Path}: {exception.Message}", ExitCodes.Failure); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return new(path, "Операция отменена.", ExitCodes.Cancelled); }
    }
}
