using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using TestingDataFactory.CLI.Configuration;

namespace TestingDataFactory.CLI.Tests;

[TestFixture]
[NonParallelizable]
public sealed class ConfigurationTests
{
    private string directory = null!;

    [SetUp]
    public void SetUp() => directory = Directory.CreateTempSubdirectory("dataforge-config-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(directory, recursive: true);

    [TestCase(true)]
    [TestCase(false)]
    public void EnvironmentOverridesJsonAndUsesDoubleUnderscoreHierarchy(bool includeFile)
    {
        var section = "test" + Guid.NewGuid().ToString("N");
        var variable = $"DATAFORGE_{section}__token";
        if (includeFile)
            File.WriteAllText(Path.Combine(directory, "dataforge.cli.json"), $"{{\"{section}\":{{\"token\":\"file\",\"other\":\"preserved\"}}}}");
        Environment.SetEnvironmentVariable(variable, "environment");
        try
        {
            using var provider = CliTestHost.Create(TextWriter.Null, TextWriter.Null, directory);
            var configuration = provider.GetRequiredService<CliConfiguration>();
            configuration.Load(null);
            Assert.That(configuration.Values[$"{section}:token"], Is.EqualTo("environment"));
            Assert.That(configuration.Values[$"{section}:other"], Is.EqualTo(includeFile ? "preserved" : null));
        }
        finally { Environment.SetEnvironmentVariable(variable, null); }
    }

    [Test]
    public async Task ExplicitFileReplacesDefaultFileAndDoesNotValidateUnusedIntegrations()
    {
        File.WriteAllText(Path.Combine(directory, "dataforge.cli.json"), "not JSON");
        File.WriteAllText(Path.Combine(directory, "chosen.json"), "{\"ai\":{\"remote\":{\"baseUrl\":17}}}");
        using var output = new StringWriter();
        using var error = new StringWriter();
        using var provider = CliTestHost.Create(output, error, directory,
            handler: (_, _) => Task.FromResult(new Commands.Check.CheckResult("test.yaml", false, [])));
        var code = await provider.GetRequiredService<CliApplication>().RunAsync(["check", "--config", "chosen.json"]);
        Assert.That(code, Is.Zero, error.ToString());
        Assert.That(provider.GetRequiredService<CliConfiguration>().Values["ai:remote:baseUrl"], Is.EqualTo("17"));
    }

    [TestCase("missing.json", null)]
    [TestCase("broken.json", "{\"apiKey\":\"test-secret-value\",")]
    [TestCase("array.json", "[]")]
    [TestCase("duplicates.json", "{\"key\":1,\"key\":2}")]
    public async Task InvalidExplicitConfigurationReturnsTwoWithoutInvokingHandler(string file, string? content)
    {
        if (content is not null) File.WriteAllText(Path.Combine(directory, file), content);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var called = false;
        using var provider = CliTestHost.Create(output, error, directory, handler: (_, _) =>
        {
            called = true;
            throw new AssertionException("Обработчик не должен запускаться.");
        });
        var code = await provider.GetRequiredService<CliApplication>().RunAsync(["check", "--config", file, "--verbose"]);
        Assert.That(code, Is.EqualTo(2), error.ToString());
        Assert.That(called, Is.False);
        Assert.That(error.ToString(), Does.Contain(file).And.Not.Contain("test-secret-value"));
    }

    [TestCase("--help")]
    [TestCase("--version")]
    public async Task MetadataCommandsIgnoreBrokenDefaultConfiguration(string flag)
    {
        File.WriteAllText(Path.Combine(directory, "dataforge.cli.json"), "broken");
        using var output = new StringWriter();
        using var error = new StringWriter();
        using var provider = CliTestHost.Create(output, error, directory);
        var code = await provider.GetRequiredService<CliApplication>().RunAsync([flag]);
        Assert.That(code, Is.Zero, error.ToString());
        Assert.That(error.ToString(), Is.Empty);
    }

    [Test]
    public void ReloadDoesNotKeepValuesFromPreviousConfiguration()
    {
        File.WriteAllText(Path.Combine(directory, "one.json"), "{\"old\":\"value\"}");
        File.WriteAllText(Path.Combine(directory, "two.json"), "{\"new\":\"value\"}");
        using var provider = CliTestHost.Create(TextWriter.Null, TextWriter.Null, directory);
        var configuration = provider.GetRequiredService<CliConfiguration>();
        configuration.Load("one.json");
        configuration.Load("two.json");
        Assert.That(configuration.Values["old"], Is.Null);
        Assert.That(configuration.Values["new"], Is.EqualTo("value"));
    }
}
