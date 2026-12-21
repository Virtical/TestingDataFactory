using System.CommandLine;

namespace TestingDataFactory.CLI.Parsing;

internal sealed class CommonCliOptions
{
    public Option<bool> Verbose { get; } = new("--verbose")
    {
        Description = "Показать технические сведения об ошибках.", Recursive = true
    };

    public Option<string?> Config { get; } = CliOptions.Value("--config", "Путь к JSON-файлу настроек.", recursive: true);
}
