using TestingDataFactory.Core.Specifications.Diagnostics;

namespace TestingDataFactory.CLI.Commands.Check;

internal sealed record CheckRequest(string? SpecificationPath);

internal sealed record CheckResult(string Path, bool AutomaticallySelected,
    IReadOnlyList<SpecificationDiagnostic> Diagnostics)
{
    public bool IsSuccess => Diagnostics.Count == 0;
}
