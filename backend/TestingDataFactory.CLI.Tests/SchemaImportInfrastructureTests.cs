using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using TestingDataFactory.CLI.Configuration;
using TestingDataFactory.CLI.Infrastructure;

namespace TestingDataFactory.CLI.Tests;

[TestFixture]
public sealed class SchemaImportInfrastructureTests
{
    private string directory = null!;

    [SetUp]
    public void SetUp() => directory = Directory.CreateTempSubdirectory("dataforge-import-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(directory, recursive: true);

    [TestCase("missing", "public")]
    [TestCase("Host=localhost;Password=secret-value", "public")]
    [TestCase("profile:child", "public")]
    [TestCase("dev", "")]
    public void MissingOrInvalidProfileDoesNotConnectOrExposeSecrets(string profile, string schema)
    {
        using var provider = CliTestHost.Create(TextWriter.Null, TextWriter.Null, directory);
        var configuration = provider.GetRequiredService<CliConfiguration>();
        configuration.Load(null);
        var reader = new PostgresSchemaReader(configuration);
        var exception = Assert.ThrowsAsync<CliInputException>(async () =>
            await reader.ReadAsync(profile, schema, CancellationToken.None));
        Assert.That(exception!.Message, Does.Not.Contain("secret-value"));
    }

    [Test]
    public void MalformedConnectionSettingsDoNotExposeSecretInExceptionChain()
    {
        File.WriteAllText(Path.Combine(directory, "dataforge.cli.json"),
            "{\"connections\":{\"dev\":{\"connectionString\":\"UnknownSetting=secret-value\"}}}");
        using var provider = CliTestHost.Create(TextWriter.Null, TextWriter.Null, directory);
        var configuration = provider.GetRequiredService<CliConfiguration>();
        configuration.Load(null);
        var reader = new PostgresSchemaReader(configuration);
        var exception = Assert.ThrowsAsync<CliInputException>(async () =>
            await reader.ReadAsync("dev", "public", CancellationToken.None));
        Assert.That(exception!.ToString(), Does.Not.Contain("secret-value"));
    }

    [Test]
    public async Task TextWriterPreservesExistingFileWithoutForceAndReplacesItWithForce()
    {
        var writer = new AtomicTextFileWriter(new CliEnvironment(directory, TextWriter.Null, TextWriter.Null));
        var file = await writer.WriteAsync("specification.yaml", "original", false, CancellationToken.None);
        Assert.ThrowsAsync<CliOutputException>(async () =>
            await writer.WriteAsync("specification.yaml", "changed", false, CancellationToken.None));
        Assert.That(File.ReadAllText(file), Is.EqualTo("original"));
        await writer.WriteAsync("specification.yaml", "changed", true, CancellationToken.None);
        Assert.That(File.ReadAllText(file), Is.EqualTo("changed"));
        Assert.That(Directory.GetFiles(directory), Is.EqualTo(new[] { file }));
    }

    [Test]
    public void CancelledTextWriteDoesNotReplaceExistingFileOrLeaveTemporaryFiles()
    {
        var file = Path.Combine(directory, "specification.yaml");
        File.WriteAllText(file, "original");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var writer = new AtomicTextFileWriter(new CliEnvironment(directory, TextWriter.Null, TextWriter.Null));
        Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(), async () =>
            await writer.WriteAsync("specification.yaml", "changed", true, cancellation.Token));
        Assert.That(File.ReadAllText(file), Is.EqualTo("original"));
        Assert.That(Directory.GetFiles(directory), Is.EqualTo(new[] { file }));
    }
}
