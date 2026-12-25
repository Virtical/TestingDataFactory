using System.Text.Json;
using TestingDataFactory.Specifications;

namespace TestingDataFactory.Projects;

// Одна запись — версия пользователя либо запрос и связанный с ним ответ ИИ.
public sealed class ProjectChatEntry
{
    public Guid ProjectId { get; init; }
    public long Revision { get; init; }
    public string? Prompt { get; init; }
    public Guid? JobId { get; init; }
    public SpecificationJob? Job { get; init; }
    public string? FileName { get; init; }
    public string? Specification { get; init; }
    public JsonElement? BuilderDocument { get; init; }
}

public sealed record ProjectChat(string Name, long Revision, IReadOnlyList<ProjectChatMessage> Entries);

public sealed record ProjectChatMessage(
    long Revision, string? Prompt, Guid? JobId, SpecificationJobStatus? Status, string? ErrorMessage,
    string? FileName, string? Specification, JsonElement? BuilderDocument);
