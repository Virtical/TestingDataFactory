using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Infrastructure;
using TestingDataFactory.Core.Specifications;

namespace TestingDataFactory.CLI.Commands.Check;

internal sealed class CheckHandler(SpecificationReader reader, SpecificationParser parser)
    : ICommandHandler<CheckRequest, CheckResult>
{
    public async Task<CheckResult> HandleAsync(CheckRequest request, CancellationToken cancellationToken)
    {
        var source = await reader.ReadAsync(request.SpecificationPath, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var parsed = parser.Parse(source.Yaml);
        var diagnostics = parsed.IsSuccess
            ? parser.ValidateGenerationOptions(parsed.Specification!).Diagnostics
            : parsed.Diagnostics;
        cancellationToken.ThrowIfCancellationRequested();
        return new(source.Path, source.AutomaticallySelected, diagnostics);
    }
}
