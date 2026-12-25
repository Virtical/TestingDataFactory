using System.Text.Json;

namespace TestingDataFactory.Api.Controllers.Request;

public sealed record UpdateProjectRequest(
    string Name,
    JsonElement BuilderDocument,
    string? YamlSource,
    string EditorView,
    long ExpectedRevision,
    string? ChatSpecification = null) : SaveProjectRequest(Name, BuilderDocument, YamlSource, EditorView);
