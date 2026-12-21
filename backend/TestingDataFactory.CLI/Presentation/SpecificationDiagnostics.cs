using TestingDataFactory.Core.Specifications.Diagnostics;

namespace TestingDataFactory.CLI.Presentation;

internal static class SpecificationDiagnostics
{
    public static void Write(TextWriter error, string file, IReadOnlyList<SpecificationDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            var position = diagnostic.Line is { } line
                ? $" (строка {line}" + (diagnostic.Column is { } column ? $", столбец {column})" : ")")
                : "";
            error.WriteLine($"{file}{position}: {diagnostic.Code} {diagnostic.Path}: {diagnostic.Message}");
            if (diagnostic.AllowedKeys is { Count: > 0 } keys)
                error.WriteLine($"Допустимые параметры: {string.Join(", ", keys)}.");
        }
    }
}
