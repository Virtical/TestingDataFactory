namespace TestingDataFactory.CLI;

internal sealed record CliEnvironment(string WorkingDirectory, TextWriter Output, TextWriter Error);
