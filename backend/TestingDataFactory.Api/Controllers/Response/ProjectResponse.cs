using System.Text.Json;

namespace TestingDataFactory.Api.Controllers.Response;

public sealed record ProjectResponse(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Revision,
    JsonElement BuilderDocument,
    string? YamlSource,
    string EditorView);
