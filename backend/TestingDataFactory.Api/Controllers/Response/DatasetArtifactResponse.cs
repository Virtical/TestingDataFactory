namespace TestingDataFactory.Api.Controllers.Response;

public sealed record DatasetArtifactResponse(
    Guid Id, Guid ProjectId, DateTimeOffset CreatedAt, string Format, string FileName, string ContentType, long SizeBytes, int Seed);
