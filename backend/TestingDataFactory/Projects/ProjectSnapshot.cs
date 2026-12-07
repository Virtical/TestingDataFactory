using System.Text.Json;

namespace TestingDataFactory.Projects;

public sealed record ProjectSnapshot(string Name, JsonElement BuilderDocument, string? YamlSource, string EditorView);
