using Microsoft.EntityFrameworkCore;
using Npgsql;
using TestingDataFactory.Data;
using TestingDataFactory.Specifications;

namespace TestingDataFactory.Projects;

public sealed class ProjectService(AppDbContext db, SpecificationJobService jobs)
{
    public async Task<Project> CreateAsync(Guid userId, ProjectSnapshot snapshot, CancellationToken cancellationToken,
        string? prompt = null, string? fileName = null)
    {
        var project = new Project(userId, snapshot, DateTimeOffset.UtcNow);
        db.Projects.Add(project);
        if (prompt is not null)
            await AddPromptAsync(project, prompt, null, cancellationToken);
        else if (fileName is not null)
            db.ProjectChatEntries.Add(new ProjectChatEntry
            {
                ProjectId = project.Id, Revision = project.Revision,
                FileName = fileName, Specification = snapshot.YamlSource
            });
        await SaveAsync(cancellationToken);
        return project;
    }

    public async Task<IReadOnlyList<ProjectSummary>> ListAsync(Guid userId, CancellationToken cancellationToken) =>
        await ForUser(userId)
            .OrderByDescending(project => project.UpdatedAt)
            .ThenBy(project => project.Id)
            .Select(project => new ProjectSummary(project.Id, project.Name, project.UpdatedAt,
                db.ProjectChatEntries.Any(entry => entry.ProjectId == project.Id)))
            .ToListAsync(cancellationToken);

    public Task<Project?> FindAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        ForUser(userId).AsNoTracking().SingleOrDefaultAsync(project => project.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        ForUser(userId).AnyAsync(project => project.Id == id, cancellationToken);

    public Task<ProjectChat?> GetChatAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        ForUser(userId).Where(project => project.Id == id)
            .Select(project => new ProjectChat(project.Name, project.Revision,
                db.ProjectChatEntries.Where(entry => entry.ProjectId == project.Id)
                    .OrderBy(entry => entry.Revision)
                    .Select(entry => new ProjectChatMessage(
                        entry.Revision, entry.Prompt, entry.JobId,
                        entry.Job == null ? null : entry.Job.Status,
                        entry.Job == null ? null : entry.Job.ErrorMessage,
                        entry.FileName, entry.Specification ?? entry.Job!.SpecificationYaml, entry.BuilderDocument))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<bool> SendPromptAsync(Guid userId, Guid id, long expectedRevision, string prompt,
        CancellationToken cancellationToken)
    {
        var project = await ForUser(userId).SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (project is null) return false;
        if (project.Revision != expectedRevision) throw new ProjectRevisionConflictException();

        var entries = db.ProjectChatEntries.Where(entry => entry.ProjectId == id);
        if (await entries.AnyAsync(entry => entry.Job != null &&
                (entry.Job.Status == SpecificationJobStatus.Queued || entry.Job.Status == SpecificationJobStatus.Running),
                cancellationToken))
            throw new ProjectRevisionConflictException();

        var latest = await entries.OrderByDescending(entry => entry.Revision)
            .Select(entry => entry.Specification ?? entry.Job!.SpecificationYaml)
            .FirstOrDefaultAsync(specification => specification != null, cancellationToken);
        project.Touch(DateTimeOffset.UtcNow);
        await AddPromptAsync(project, prompt, latest, cancellationToken);
        await SaveAsync(cancellationToken);
        return true;
    }

    private async Task AddPromptAsync(Project project, string prompt, string? latest, CancellationToken cancellationToken)
    {
        var request = latest is null ? prompt : $"""
            Внеси изменения в последнюю версию спецификации. Сохрани всё, чего не касается уточнение.
            Верни полную спецификацию в YAML.

            Текущая спецификация:
            {latest}

            Уточнение пользователя:
            {prompt}
            """;
        var job = await jobs.EnqueueAsync(project.UserId, request, cancellationToken);
        db.ProjectChatEntries.Add(new ProjectChatEntry
        {
            ProjectId = project.Id, Revision = project.Revision, Prompt = prompt, Job = job
        });
    }

    public async Task<Project?> UpdateAsync(
        Guid userId,
        Guid id,
        ProjectSnapshot snapshot,
        long expectedRevision,
        CancellationToken cancellationToken,
        string? chatSpecification = null)
    {
        var project = await ForUser(userId).SingleOrDefaultAsync(project => project.Id == id, cancellationToken);
        if (project is null)
            return null;
        if (project.Revision != expectedRevision)
            throw new ProjectRevisionConflictException();

        project.Save(snapshot, DateTimeOffset.UtcNow);
        if (chatSpecification is not null)
            db.ProjectChatEntries.Add(new ProjectChatEntry
            {
                ProjectId = id, Revision = project.Revision, Specification = chatSpecification,
                BuilderDocument = snapshot.YamlSource is null ? snapshot.BuilderDocument : null
            });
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
            { SqlState: PostgresErrorCodes.UniqueViolation, TableName: nameof(AppDbContext.ProjectChatEntries) })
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
