using System.Text;

namespace TestingDataFactory.CLI.Infrastructure;

internal sealed class AtomicTextFileWriter(CliEnvironment environment)
{
    public async Task<string> WriteAsync(string requestedPath, string content, bool force, CancellationToken token)
    {
        var path = requestedPath;
        string? temporary = null;
        try
        {
            token.ThrowIfCancellationRequested();
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            path = Path.GetFullPath(path, environment.WorkingDirectory);
            var parent = Path.GetDirectoryName(path)!;
            if (Directory.Exists(path) || (!force && File.Exists(path)))
                throw new CliOutputException(path, "Путь уже существует. Для замены файла укажите --force.");
            Directory.CreateDirectory(parent);
            temporary = Path.Combine(parent, ".dataforge-" + Guid.NewGuid().ToString("N") + ".tmp");
            await File.WriteAllTextAsync(temporary, content, new UTF8Encoding(false), token);
            token.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite: force);
            return path;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new CliOutputException(path, "Не удалось сохранить файл. Проверьте путь, наличие файла и права доступа.", exception);
        }
        finally { if (temporary is not null && File.Exists(temporary)) File.Delete(temporary); }
    }
}
