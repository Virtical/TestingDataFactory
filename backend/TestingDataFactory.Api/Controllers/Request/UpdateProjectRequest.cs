using System.Text.Json;

namespace TestingDataFactory.Api.Controllers.Request;

public sealed record UpdateProjectRequest(
    string Name,
    JsonElement BuilderDocument,
    string? YamlSource,
    string EditorView,
    long ExpectedRevision) : SaveProjectRequest(Name, BuilderDocument, YamlSource, EditorView);
