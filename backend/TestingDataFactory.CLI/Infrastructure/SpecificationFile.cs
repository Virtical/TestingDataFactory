namespace TestingDataFactory.CLI.Infrastructure;

internal static class SpecificationFile
{
    public static string Resolve(string? requestedPath, string workingDirectory)
    {
        if (requestedPath is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(requestedPath);
            return Path.GetFullPath(requestedPath, workingDirectory);
        }

        var candidates = Directory.EnumerateFiles(workingDirectory, "*", SearchOption.TopDirectoryOnly)
            .Where(path => Path.GetExtension(path).Equals(".yaml", StringComparison.OrdinalIgnoreCase) ||
                           Path.GetExtension(path).Equals(".yml", StringComparison.OrdinalIgnoreCase))
            .Take(2).ToArray();
        return candidates.Length switch
        {
            1 => candidates[0],
            0 => throw new SpecificationFileException("В текущем каталоге нет YAML-файлов. Укажите путь к спецификации явно."),
            _ => throw new SpecificationFileException("В текущем каталоге несколько YAML-файлов. Укажите путь к спецификации явно.")
        };
    }
}

internal sealed class SpecificationFileException(string message) : Exception(message);
