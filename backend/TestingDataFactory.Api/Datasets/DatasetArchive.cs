using Microsoft.EntityFrameworkCore;
using TestingDataFactory.Api.Controllers.Response;
using TestingDataFactory.Data;
using TestingDataFactory.Datasets;

namespace TestingDataFactory.Api.Datasets;

public sealed class DatasetArchive(AppDbContext db, DatasetObjectStorage storage)
{
    internal async Task<Guid> SaveAsync(
        Guid userId,
        Guid projectId,
        string format,
        string fileName,
        string contentType,
        int seed,
        Stream file,
        CancellationToken token)
    {
        var artifact = new DatasetArtifact(userId, projectId, storage.Bucket, format, fileName, contentType, file.Length, seed);
        db.DatasetArtifacts.Add(artifact);
        await db.SaveChangesAsync(token);

        await storage.UploadAsync(artifact, file, token);

        // Фиксируем успешную загрузку, даже если клиент закрыл скачивание.
        artifact.MarkStored();
        await db.SaveChangesAsync(CancellationToken.None);
        return artifact.Id;
    }

    internal async Task<IReadOnlyList<DatasetArtifactResponse>> ListAsync(
        Guid userId, Guid projectId, CancellationToken token) =>
        await StoredBy(userId)
            .Where(artifact => artifact.ProjectId == projectId)
            .OrderByDescending(artifact => artifact.CreatedAt)
            .ThenBy(artifact => artifact.Id)
            .Select(artifact => new DatasetArtifactResponse(artifact.Id, artifact.ProjectId, artifact.CreatedAt, artifact.Format,
                artifact.FileName, artifact.ContentType, artifact.SizeBytes, artifact.Seed))
            .ToListAsync(token);

    internal Task<DatasetArtifact?> FindAsync(Guid userId, Guid id, CancellationToken token) =>
        StoredBy(userId).SingleOrDefaultAsync(artifact => artifact.Id == id, token);

    private IQueryable<DatasetArtifact> StoredBy(Guid userId) =>
        db.DatasetArtifacts.AsNoTracking().Where(artifact => artifact.UserId == userId && artifact.StoredAt != null);
}
