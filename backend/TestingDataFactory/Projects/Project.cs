using System.Text.Json;

namespace TestingDataFactory.Projects;

public sealed class Project
{
    public const int MaxNameLength = 200;

    private Project() { }

    internal Project(Guid userId, ProjectSnapshot snapshot, DateTimeOffset now)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        CreatedAt = now;
        Save(snapshot, now);
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Name { get; private set; } = null!;
    public JsonElement BuilderDocument { get; private set; }
    public string? YamlSource { get; private set; }
    public string EditorView { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public long Revision { get; private set; }

    internal void Save(ProjectSnapshot snapshot, DateTimeOffset now)
    {
        Name = snapshot.Name;
        BuilderDocument = snapshot.BuilderDocument;
        YamlSource = snapshot.YamlSource;
        EditorView = snapshot.EditorView;
        Touch(now);
    }

    internal void Touch(DateTimeOffset now)
    {
        UpdatedAt = now;
        Revision++;
    }
}
