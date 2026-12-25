namespace TestingDataFactory.Datasets;

public sealed class DatasetArtifact
{
    private DatasetArtifact() { }

    public DatasetArtifact(Guid userId, Guid projectId, string bucket, string format, string fileName, string contentType,
        long sizeBytes, int seed)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        ProjectId = projectId;
        Bucket = bucket;
        ObjectKey = $"datasets/{userId:N}/{Id:N}/{fileName}";
        Format = format;
        FileName = fileName;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        Seed = seed;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid ProjectId { get; private set; }
    public string Bucket { get; private set; } = null!;
    public string ObjectKey { get; private set; } = null!;
    public string Format { get; private set; } = null!;
    public string FileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public long SizeBytes { get; private set; }
    public int Seed { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? StoredAt { get; private set; }

    public void MarkStored() => StoredAt = DateTimeOffset.UtcNow;
}
