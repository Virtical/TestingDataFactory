using Microsoft.EntityFrameworkCore;
using Npgsql;
using TestingDataFactory.Data;

namespace TestingDataFactory.Projects;

public sealed class ProjectService(AppDbContext db)
{
    public async Task<Project> CreateAsync(Guid userId, ProjectSnapshot snapshot, CancellationToken cancellationToken)
    {
        var project = new Project(userId, snapshot, DateTimeOffset.UtcNow);
        db.Projects.Add(project);
        await SaveAsync(cancellationToken);
        return project;
    }

    public async Task<IReadOnlyList<ProjectSummary>> ListAsync(Guid userId, CancellationToken cancellationToken) =>
        await ForUser(userId)
            .OrderByDescending(project => project.UpdatedAt)
            .ThenBy(project => project.Id)
            .Select(project => new ProjectSummary(project.Id, project.Name, project.UpdatedAt))
            .ToListAsync(cancellationToken);

    public Task<Project?> FindAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        ForUser(userId).AsNoTracking().SingleOrDefaultAsync(project => project.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        ForUser(userId).AnyAsync(project => project.Id == id, cancellationToken);

    public async Task<Project?> UpdateAsync(
        Guid userId,
        Guid id,
        ProjectSnapshot snapshot,
        long expectedRevision,
        CancellationToken cancellationToken)
    {
        var project = await ForUser(userId).SingleOrDefaultAsync(project => project.Id == id, cancellationToken);
        if (project is null)
            return null;
        if (project.Revision != expectedRevision)
            throw new ProjectRevisionConflictException();

        project.Save(snapshot, DateTimeOffset.UtcNow);
        await SaveAsync(cancellationToken);
        return project;
    }

    private IQueryable<Project> ForUser(Guid userId) => db.Projects.Where(project => project.UserId == userId);

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ProjectRevisionConflictException();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UntranslatableCharacter or PostgresErrorCodes.CharacterNotInRepertoire
                or PostgresErrorCodes.NumericValueOutOfRange
        })
        {
            throw new InvalidProjectSnapshotException(exception);
        }
    }
}
