using System.Text;

namespace TestingDataFactory.CLI.Infrastructure;

internal sealed record SpecificationSource(string Path, string Yaml, bool AutomaticallySelected);

internal sealed class SpecificationReader(CliEnvironment environment)
{
    public async Task<SpecificationSource> ReadAsync(string? requested, CancellationToken cancellationToken)
    {
        string? path = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            path = SpecificationFile.Resolve(requested, environment.WorkingDirectory);
            var yaml = await File.ReadAllTextAsync(path, new UTF8Encoding(false, true), cancellationToken);
            return new(path, yaml, requested is null);
        }
        catch (SpecificationFileException exception)
        {
            throw new CliInputException(environment.WorkingDirectory, exception.Message, exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            var reason = exception switch
            {
                FileNotFoundException or DirectoryNotFoundException => "Файл или каталог не найден.",
                UnauthorizedAccessException => "Нет доступа к файлу или вместо файла указан каталог.",
                DecoderFallbackException => "Некорректная кодировка файла; ожидается UTF-8.",
                ArgumentException or NotSupportedException => "Некорректный путь к спецификации.",
                _ => "Ошибка чтения файла или каталога."
            };
            throw new CliInputException(path ?? requested ?? environment.WorkingDirectory, reason, exception);
        }
    }
}
