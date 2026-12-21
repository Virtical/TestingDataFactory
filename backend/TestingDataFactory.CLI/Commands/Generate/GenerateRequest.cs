using TestingDataFactory.Core.Specifications.Model;
using TestingDataFactory.Core.Specifications.Diagnostics;

namespace TestingDataFactory.CLI.Commands.Generate;

internal sealed record GenerationParameters(int? Seed, IReadOnlyDictionary<string, int> Rows,
    GenerationMode? Mode, string? Locale, string? Format, char? Delimiter, string? Dialect, string? Style);

internal sealed record GenerateRequest(string? SpecificationPath, GenerationParameters Parameters,
    string? OutputDirectory, bool Force);

internal sealed record GenerateResult(string Path, bool AutomaticallySelected, int? Seed,
    IReadOnlyList<string> Files, IReadOnlyList<SpecificationDiagnostic> Diagnostics);
