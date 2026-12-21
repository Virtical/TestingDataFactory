using TestingDataFactory.Core.Generation;

namespace TestingDataFactory.CLI.Infrastructure;

internal sealed class DatasetFileWriter(CliEnvironment environment)
{
    public async Task<IReadOnlyList<string>> WriteAsync(GenerationResult generated, string format,
        string? requestedDirectory, bool force, string sourcePath, CancellationToken token)
    {
        var target = environment.WorkingDirectory;
        string? staging = null;
        var cleanUp = true;
        var published = new List<string>();
        var backups = new List<(string Original, string Backup)>();
        try
        {
            target = Path.GetFullPath(requestedDirectory ?? target, environment.WorkingDirectory);
            Directory.CreateDirectory(target);
            staging = Path.Combine(target, ".dataforge-" + Guid.NewGuid().ToString("N") + ".tmp");
            Directory.CreateDirectory(staging);
            var data = Path.Combine(staging, "data");
            if (format == "csv") await generated.WriteCsvDirectoryAsync(data, token);
            else
            {
                Directory.CreateDirectory(data);
                await using var stream = new FileStream(Path.Combine(data, "dataset.json"), FileMode.CreateNew, FileAccess.Write);
                await generated.WriteJsonAsync(stream, token);
            }
            var files = Directory.GetFiles(data).Order(StringComparer.Ordinal).ToArray();
            foreach (var file in files)
            {
                var destination = Path.Combine(target, Path.GetFileName(file));
                if (string.Equals(destination, sourcePath, StringComparison.OrdinalIgnoreCase))
                    throw new CliOutputException(destination, "Нельзя заменить входную спецификацию.");
                if (Directory.Exists(destination) || (File.Exists(destination) && !force))
                    throw new CliOutputException(destination, "Путь уже существует. Для замены файла укажите --force.");
            }
            var backupDirectory = Directory.CreateDirectory(Path.Combine(staging, "backup")).FullName;
            try
            {
                foreach (var file in files)
                {
                    token.ThrowIfCancellationRequested();
                    var destination = Path.Combine(target, Path.GetFileName(file));
                    if (File.Exists(destination))
                    {
                        if (!force) throw new CliOutputException(destination, "Файл уже существует. Укажите --force.");
                        var backup = Path.Combine(backupDirectory, Path.GetFileName(file));
                        File.Move(destination, backup);
                        backups.Add((destination, backup));
                    }
                    File.Move(file, destination);
                    published.Add(destination);
                }
            }
            catch
            {
                try
                {
                    foreach (var file in published) File.Delete(file);
                    foreach (var (original, backup) in backups) File.Move(backup, original);
                }
                catch (Exception rollbackError) when (rollbackError is IOException or UnauthorizedAccessException)
                {
                    cleanUp = false;
                    throw new CliOutputException(staging, "Не удалось восстановить заменённые файлы. Резервные копии сохранены здесь.", rollbackError);
                }
                throw;
            }
            return published.AsReadOnly();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidOperationException)
        {
            throw new CliOutputException(target, "Не удалось сформировать или сохранить данные. Проверьте путь, доступ и ограничения генерации.", exception);
        }
        finally
        {
            if (cleanUp && staging is not null && Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }
    }
}
