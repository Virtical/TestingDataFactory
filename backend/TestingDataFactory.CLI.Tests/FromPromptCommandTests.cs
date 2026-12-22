using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using TestingDataFactory.CLI.Commands.FromPrompt;
using TestingDataFactory.SpecificationGeneration;
using TestingDataFactory.SpecificationGeneration.Model;

namespace TestingDataFactory.CLI.Tests;

[TestFixture]
[NonParallelizable]
public sealed class FromPromptCommandTests
{
    private string directory = null!;
    internal const string ValidYaml = "spec_version: '1.0'\ntables: { users: { fields: { id: { type: uuid, primary: true } } } }";
    private readonly Dictionary<string, string?> savedEnvironment = new();

    [SetUp]
    public void SetUp()
    {
        foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
            if (((string)entry.Key).StartsWith("DATAFORGE_AI", StringComparison.OrdinalIgnoreCase))
            {
                savedEnvironment[(string)entry.Key] = (string?)entry.Value;
                Environment.SetEnvironmentVariable((string)entry.Key, null);
            }
        directory = Directory.CreateTempSubdirectory("dataforge-prompt-").FullName;
        Config();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var (key, value) in savedEnvironment) Environment.SetEnvironmentVariable(key, value);
        savedEnvironment.Clear();
        Directory.Delete(directory, recursive: true);
    }

    private void Config(bool warn = true, string localAddress = "http://127.0.0.1:11434/v1") =>
        File.WriteAllText(Path.Combine(directory, "dataforge.cli.json"), JsonSerializer.Serialize(new
        {
            ai = new
            {
                defaultProvider = "local", warnOnRemote = warn,
                local = new { baseUrl = localAddress, model = "local-test" },
                remote = new { baseUrl = "https://example.invalid/v1", model = "remote-test", apiKey = "test-secret-value" }
            }
        }));

    [Test]
    public async Task SavesSpecificationAndGeneratesDataWhenRequested()
    {
        var fake = new FakeGenerator();
        var result = await Run(fake, "from-prompt", "описание", "--generate", "--format", "json", "--rows", "users=3", "--seed", "42", "--data-out", "data");
        Assert.That(result.Code, Is.Zero, result.Error);
        Assert.That(fake.Local, Is.True);
        Assert.That(File.ReadAllText(Path.Combine(directory, "specification.yaml")), Is.EqualTo(ValidYaml));
        using var data = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "data", "dataset.json")));
        Assert.That(data.RootElement.GetProperty("users").GetArrayLength(), Is.EqualTo(3));
        Assert.That(result.Output, Does.Contain("Seed: 42"));
        Assert.That(result.Error, Does.Not.Contain("внешнему"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task RemoteWarningAppearsBeforeRequestAndCanBeDisabled(bool warn)
    {
        Config(warn);
        var fake = new FakeGenerator();
        var result = await Run(fake, "from-prompt", "описание", "--ai", "remote");
        Assert.That(result.Code, Is.Zero, result.Error);
        Assert.That(fake.NoticeAtRequest.Contains("внешнему"), Is.EqualTo(warn));
        Assert.That(fake.Local, Is.False);
        Assert.That(result.Error, Does.Not.Contain("test-secret-value"));
    }

    [Test]
    public async Task ExistingFileIsPreservedWithoutCallingModel()
    {
        var file = Path.Combine(directory, "specification.yaml");
        File.WriteAllText(file, "original");
        var fake = new FakeGenerator();
        var rejected = await Run(fake, "from-prompt", "описание");
        Assert.That(rejected.Code, Is.EqualTo(1));
        Assert.That(fake.Calls, Is.Zero);
        Assert.That(File.ReadAllText(file), Is.EqualTo("original"));
        var forced = await Run(fake, "from-prompt", "описание", "--force");
        Assert.That(forced.Code, Is.Zero, forced.Error);
        Assert.That(File.ReadAllText(file), Is.EqualTo(ValidYaml));
    }

    [TestCase("--seed", "42")]
    [TestCase("--data-out", "data")]
    public async Task DataOptionsWithoutGenerateAreRejectedBeforeModel(string option, string value)
    {
        var fake = new FakeGenerator();
        var result = await Run(fake, "from-prompt", "описание", option, value);
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(fake.Calls, Is.Zero);
    }

    [Test]
    public async Task LocalProfileCannotUseExternalEndpoint()
    {
        Config(localAddress: "https://example.invalid/v1");
        var fake = new FakeGenerator();
        var result = await Run(fake, "from-prompt", "описание", "--ai", "local");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(fake.Calls, Is.Zero);
        Assert.That(result.Error, Does.Contain("loopback"));
    }

    [Test]
    public async Task FailedModelDoesNotCreateSpecification()
    {
        var fake = new FakeGenerator { Result = new SpecificationGenerationResult.Failed("FAILED", "Не удалось получить спецификацию.") };
        var result = await Run(fake, "from-prompt", "описание");
        Assert.That(result.Code, Is.EqualTo(1));
        Assert.That(File.Exists(Path.Combine(directory, "specification.yaml")), Is.False);
    }

    [Test]
    public async Task FailedDataGenerationKeepsValidSpecificationAndReportsPath()
    {
        var result = await Run(new FakeGenerator(), "from-prompt", "описание", "--generate", "--format", "sql");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(File.ReadAllText(Path.Combine(directory, "specification.yaml")), Is.EqualTo(ValidYaml));
        Assert.That(result.Output, Does.Contain("specification.yaml"));
    }

    [Test]
    public async Task TransientFailureReturnsOneWithoutExposingProviderDetails()
    {
        var result = await Run(new FakeGenerator { TransientFailure = true }, "from-prompt", "описание");
        Assert.That(result.Code, Is.EqualTo(1));
        Assert.That(result.Error, Does.Contain("Модель недоступна"));
    }

    [Test]
    public async Task ForceCannotOverwriteConfigurationOrSendPrompt()
    {
        var path = Path.Combine(directory, "dataforge.cli.json");
        var original = File.ReadAllText(path);
        var fake = new FakeGenerator();
        var result = await Run(fake, "from-prompt", "описание", "--out", "dataforge.cli.json", "--force");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(fake.Calls, Is.Zero);
        Assert.That(File.ReadAllText(path), Is.EqualTo(original));
    }

    private async Task<(int Code, string Output, string Error)> Run(FakeGenerator fake, params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        fake.Error = error;
        using var provider = CliTestHost.Create(output, error, directory,
            configure: services => services.AddSingleton<IPromptSpecificationGenerator>(fake));
        var code = await provider.GetRequiredService<CliApplication>().RunAsync(args);
        return (code, output.ToString(), error.ToString());
    }

    private sealed class FakeGenerator : IPromptSpecificationGenerator
    {
        public int Calls { get; private set; }
        public bool Local { get; private set; }
        public bool TransientFailure { get; init; }
        public string NoticeAtRequest { get; private set; } = "";
        public TextWriter Error { get; set; } = TextWriter.Null;
        public SpecificationGenerationResult Result { get; init; } = new SpecificationGenerationResult.Succeeded(ValidYaml);
        public Task<SpecificationGenerationResult> GenerateAsync(string prompt, PromptModelSettings settings, CancellationToken token)
        {
            Calls++;
            Local = settings.Local;
            NoticeAtRequest = Error.ToString() ?? "";
            if (TransientFailure) throw new TransientModelException();
            return Task.FromResult(Result);
        }
    }
}
