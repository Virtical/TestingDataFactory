using System.Text;

namespace TestingDataFactory.CLI.Infrastructure;

internal sealed class AtomicTextFileWriter(CliEnvironment environment)
{
    public string Resolve(string path)
    {
        try { ArgumentException.ThrowIfNullOrWhiteSpace(path); return Path.GetFullPath(path, environment.WorkingDirectory); }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        { throw new CliInputException("--out", "Некорректный путь к YAML-файлу."); }
    }

    public void EnsureCanWrite(string path, bool force)
    {
        if (Directory.Exists(path) || (!force && File.Exists(path)))
            throw new CliOutputException(path, "Путь уже существует. Для замены файла укажите --force.");
    }

    public async Task<string> WriteAsync(string path, string content, bool force, CancellationToken token)
    {
        string? temporary = null;
        try
        {
            token.ThrowIfCancellationRequested();
            path = Resolve(path);
            EnsureCanWrite(path, force);
            var parent = Path.GetDirectoryName(path)!;
            Directory.CreateDirectory(parent);
            temporary = Path.Combine(parent, ".dataforge-" + Guid.NewGuid().ToString("N") + ".tmp");
            await File.WriteAllTextAsync(temporary, content, new UTF8Encoding(false), token);
            token.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite: force);
            return path;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        { throw new CliOutputException(path, "Не удалось сохранить YAML-файл. Проверьте путь и права доступа.", exception); }
        finally { if (temporary is not null && File.Exists(temporary)) File.Delete(temporary); }
    }
}
