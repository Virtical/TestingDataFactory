using TestingDataFactory.Core.Specifications.Diagnostics;

namespace TestingDataFactory.SpecificationGeneration.Validation;

public interface ISpecificationValidator
{
    Task<IReadOnlyList<SpecificationDiagnostic>> ValidateAsync(string yaml, CancellationToken cancellationToken);
}
