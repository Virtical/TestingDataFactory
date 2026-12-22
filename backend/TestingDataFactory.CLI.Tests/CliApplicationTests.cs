using System.CommandLine;
using NUnit.Framework;
using Microsoft.Extensions.DependencyInjection;
using TestingDataFactory.CLI.Commands.Check;
using TestingDataFactory.CLI.Parsing;
using SpecificationFormat = TestingDataFactory.Core.Specifications.SpecificationFormat;

namespace TestingDataFactory.CLI.Tests;

[TestFixture]
public sealed class CliApplicationTests
{
    [TestCase("--help")]
    [TestCase("generate", "--help")]
    [TestCase("check", "--help")]
    [TestCase("validate", "--help")]
    [TestCase("from-prompt", "--help")]
    [TestCase("import-schema", "--help")]
    public async Task HelpDoesNotExecuteCommandsOrReadConfiguration(params string[] args)
    {
        var result = await Run(args.Concat(new[] { "--config", "does-not-exist.json" }).ToArray(),
            (_, _) => throw new AssertionException("Обработчик не должен запускаться."));
        Assert.That(result.Code, Is.Zero);
        Assert.That(result.Output, Does.Contain("--help"));
        Assert.That(result.Error, Is.Empty);
    }

    [Test]
    public async Task VersionIncludesSupportedSpecificationVersions()
    {
        var result = await Run(["--version"]);
        Assert.That(result.Code, Is.Zero);
        Assert.That(result.Output, Does.Contain("DataForge").And.Contain("spec_version"));
        foreach (var version in SpecificationFormat.SupportedVersions)
            Assert.That(result.Output, Does.Contain(version));
    }

    [TestCase("unknown")]
    [TestCase("generate", "--unknown")]
    [TestCase("generate", "--seed", "abc")]
    [TestCase("generate", "--seed", "2147483648")]
    [TestCase("generate", "--seed")]
    [TestCase("generate", "--rows")]
    [TestCase("generate", "--format", "xml")]
    [TestCase("generate", "--dialect", "mysql")]
    [TestCase("generate", "one.yaml", "two.yaml")]
    [TestCase("generate", "--out", "one", "--out", "two")]
    [TestCase("generate", "--seed", "1", "--seed", "2")]
    [TestCase("validate", "shop.yaml", "data.json", "--strict", "--strict")]
    [TestCase("validate")]
    [TestCase("import-schema")]
    [TestCase("from-prompt")]
    [TestCase("@missing-response-file")]
    public async Task InvalidSyntaxReturnsTwoWithoutExecutingHandler(params string[] args)
    {
        var result = await Run(args, (_, _) => throw new AssertionException("Вызван обработчик."));
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(result.Error, Does.Contain("Ошибка аргументов:"));
        Assert.That(result.Output, Is.Empty);
    }

    [Test]
    public void RepeatedRowsAndNegativeSeedAreParsedUnchanged()
    {
        using var provider = CliTestHost.Create(TextWriter.Null, TextWriter.Null);
        var parsed = provider.GetRequiredService<CliRootCommandFactory>().Create()
            .Parse(["generate", "--seed", "-42", "--rows", "customers=10", "--rows", "products=20"]);
        Assert.That(parsed.Errors, Is.Empty);
        Assert.That(parsed.GetValue<int?>("--seed"), Is.EqualTo(-42));
        Assert.That(parsed.GetValue<string[]>("--rows"), Is.EqualTo(new[] { "customers=10", "products=20" }));
    }

    [TestCase("check")]
    [TestCase("generate")]
    public void SpecificationPathIsOptionalInSyntax(string command)
    {
        using var provider = CliTestHost.Create(TextWriter.Null, TextWriter.Null);
        var parsed = provider.GetRequiredService<CliRootCommandFactory>().Create().Parse([command]);
        Assert.That(parsed.Errors, Is.Empty);
    }

    [Test]
    public async Task PlaceholderNeverReportsSuccess()
    {
        var result = await Run(["validate", "spec.yaml", "data.json"]);
        Assert.That(result.Code, Is.EqualTo(1));
        Assert.That(result.Error, Does.Contain("пока не реализована"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task UnexpectedExceptionDoesNotExposeMessage(bool verbose)
    {
        var args = verbose ? new[] { "check", "--verbose" } : new[] { "check" };
        var result = await Run(args, (_, _) => throw new InvalidOperationException("secret-value"));
        Assert.That(result.Code, Is.EqualTo(1));
        Assert.That(result.Error, Does.Not.Contain("secret-value"));
        Assert.That(result.Error.Contains(nameof(InvalidOperationException)), Is.EqualTo(verbose));
    }

    [Test]
    public async Task CancellationReturns130()
    {
        var result = await Run(["check"], (_, _) => throw new OperationCanceledException());
        Assert.That(result.Code, Is.EqualTo(130));
        Assert.That(result.Error, Does.Contain("отменена"));
    }

    [Test]
    public void VerboseAndConfigAreAvailableBeforeTheCommand()
    {
        using var provider = CliTestHost.Create(TextWriter.Null, TextWriter.Null);
        var parsed = provider.GetRequiredService<CliRootCommandFactory>().Create()
            .Parse(["--config", "settings.json", "--verbose", "check"]);
        Assert.That(parsed.Errors, Is.Empty);
        Assert.That(parsed.GetValue<string>("--config"), Is.EqualTo("settings.json"));
        Assert.That(parsed.GetValue<bool>("--verbose"), Is.True);
    }

    private static async Task<(int Code, string Output, string Error)> Run(string[] args,
        Func<CheckRequest, CancellationToken, Task<CheckResult>>? handler = null)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        using var provider = CliTestHost.Create(output, error, handler: handler);
        var code = await provider.GetRequiredService<CliApplication>().RunAsync(args);
        return (code, output.ToString(), error.ToString());
    }
}
