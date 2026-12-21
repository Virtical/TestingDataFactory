namespace TestingDataFactory.CLI.Infrastructure;

internal sealed class CliInputException(string path, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public string Path { get; } = path;
}
