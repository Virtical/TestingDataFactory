using Microsoft.Extensions.Configuration;
using System.Text.Json;
using TestingDataFactory.CLI.Infrastructure;

namespace TestingDataFactory.CLI.Configuration;

internal sealed class CliConfiguration(CliEnvironment environment) : IDisposable
{
    private IConfigurationRoot? current;
    public string? SourcePath { get; private set; }

    public IConfiguration Values => current ?? throw new InvalidOperationException("Настройки ещё не загружены.");

    public void Load(string? requestedPath)
    {
        Dispose();
        var path = requestedPath ?? "dataforge.cli.json";
        try
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            path = Path.GetFullPath(path, environment.WorkingDirectory);
            var builder = new ConfigurationBuilder();
            // JSON читается только при выполнении операции; справка и версия не зависят от него.
            // Настройки отдельных интеграций будут проверяться при их использовании.
            if (requestedPath is not null || File.Exists(path) || Directory.Exists(path))
            {
                using var stream = File.OpenRead(path);
                current = builder.AddJsonStream(stream).AddEnvironmentVariables("DATAFORGE_").Build();
                SourcePath = path;
            }
            else current = builder.AddEnvironmentVariables("DATAFORGE_").Build();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or FormatException or JsonException or NotSupportedException)
        {
            var reason = exception switch
            {
                FileNotFoundException or DirectoryNotFoundException => "Файл настроек не найден.",
                UnauthorizedAccessException => "Нет доступа к настройкам или вместо файла указан каталог.",
                FormatException or InvalidDataException or JsonException => "Некорректный JSON-файл настроек.",
                ArgumentException or NotSupportedException => "Некорректный путь к настройкам.",
                _ => "Не удалось прочитать файл настроек."
            };
            throw new CliInputException(path, reason, exception);
        }
    }

    public void Dispose()
    {
        (current as IDisposable)?.Dispose();
        current = null;
        SourcePath = null;
    }
}
