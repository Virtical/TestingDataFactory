namespace TestingDataFactory.SpecificationGeneration;

public interface ISpecificationGenerationService
{
    Task<SpecificationGenerationResult> GenerateAsync(string prompt, CancellationToken cancellationToken);
}
