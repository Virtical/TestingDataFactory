namespace TestingDataFactory.Api.Controllers.Response;

public sealed record DatasetArtifactResponse(
    Guid Id, DateTimeOffset CreatedAt, string Format, string FileName, string ContentType, long SizeBytes, int Seed);
