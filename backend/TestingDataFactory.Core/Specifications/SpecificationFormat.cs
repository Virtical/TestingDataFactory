namespace TestingDataFactory.Core.Specifications;

public static class SpecificationFormat
{
    public const string CurrentVersion = "1.0";
    public static IReadOnlyList<string> SupportedVersions { get; } = Array.AsReadOnly(new[] { CurrentVersion });
}
