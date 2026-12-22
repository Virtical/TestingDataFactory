using TestingDataFactory.CLI.Commands.Generate;
using TestingDataFactory.SpecificationGeneration;

namespace TestingDataFactory.CLI.Commands.FromPrompt;

internal sealed record FromPromptRequest(string Prompt, string? Provider, string OutputFile, bool Force,
    GenerationParameters? Generation, string? DataDirectory);
internal sealed record FromPromptResult(string? SpecificationFile, string? Error, int ExitCode, GenerateResult? Data = null);

internal interface IPromptSpecificationGenerator
{
    Task<SpecificationGenerationResult> GenerateAsync(string prompt, PromptModelSettings settings, CancellationToken token);
}
internal interface IRemoteModelNotice { void Write(); }
