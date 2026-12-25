using System.Text.Json;

namespace TestingDataFactory.Api.Controllers.Request;

public record SaveProjectRequest(string Name, JsonElement BuilderDocument, string? YamlSource, string EditorView);
