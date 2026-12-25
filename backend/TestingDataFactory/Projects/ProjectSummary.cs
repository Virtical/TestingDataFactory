namespace TestingDataFactory.Projects;

public sealed record ProjectSummary(Guid Id, string Name, DateTimeOffset UpdatedAt, bool HasChat);
