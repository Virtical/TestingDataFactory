using TestingDataFactory.Core.Specifications.Diagnostics;

namespace TestingDataFactory.SpecificationGeneration.Model;

public sealed record SpecificationCorrection(string Yaml, IReadOnlyList<SpecificationDiagnostic> Diagnostics);
