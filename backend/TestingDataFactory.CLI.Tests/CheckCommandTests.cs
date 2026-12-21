using System.Text;
using NUnit.Framework;
using Microsoft.Extensions.DependencyInjection;

namespace TestingDataFactory.CLI.Tests;

[TestFixture]
public sealed class CheckCommandTests
{
    private string directory = null!;
    private const string Valid = """
        spec_version: '1.0'
        tables:
          customers:
            fields:
              id: { type: integer, primary: true }
        """;

    [SetUp]
    public void SetUp() => directory = Directory.CreateTempSubdirectory("dataforge-check-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(directory, recursive: true);

    [Test]
    public async Task ValidExplicitFileReturnsZeroWithoutCreatingData()
    {
        var file = Write("shop.yaml", Valid);
        var result = await Run("check", file);
        Assert.That(result.Code, Is.Zero, result.Error);
        Assert.That(result.Output, Does.Contain("Спецификация корректна").And.Contain(file));
        Assert.That(result.Error, Is.Empty);
        Assert.That(Directory.GetFiles(directory), Is.EqualTo(new[] { file }));
        Assert.That(File.ReadAllText(file), Is.EqualTo(Valid));
    }

    [TestCase("shop.yaml")]
    [TestCase("SHOP.YML")]
    public async Task SingleYamlFileIsSelectedWithoutScanningSubdirectories(string name)
    {
        var file = Write(name, Valid);
        Directory.CreateDirectory(Path.Combine(directory, "nested"));
        File.WriteAllText(Path.Combine(directory, "nested", "other.yaml"), Valid);
        Write("notes.txt", "not YAML");
        var result = await Run("check");
        Assert.That(result.Code, Is.Zero, result.Error);
        Assert.That(result.Error, Does.Contain("Выбрана спецификация:").And.Contain(file));
    }

    [Test]
    public async Task NoYamlFileReturnsTwo()
    {
        var result = await Run("check");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(result.Error, Does.Contain("нет YAML-файлов").And.Contain(directory));
    }

    [Test]
    public async Task MultipleFilesAreAmbiguousEvenWhenOneIsInvalid()
    {
        Write("valid.yaml", Valid);
        Write("invalid.yml", "[");
        var result = await Run("check");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(result.Error, Does.Contain("несколько YAML-файлов"));
    }

    [Test]
    public async Task ExplicitRelativePathTakesPrecedenceOverAutomaticChoice()
    {
        Write("one.yaml", "[");
        Write("two.yaml", "[");
        Write("chosen.yaml", Valid);
        var result = await Run("check", "chosen.yaml");
        Assert.That(result.Code, Is.Zero, result.Error);
        Assert.That(result.Error, Is.Empty);
    }

    [Test]
    public async Task MissingExplicitFileDoesNotFallBackToExistingYaml()
    {
        Write("valid.yaml", Valid);
        var result = await Run("check", "missing.yaml");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(result.Error, Does.Contain("missing.yaml").And.Contain("не найден"));
        Assert.That(result.Output, Is.Empty);
    }

    [TestCase("spec_version: '1.0'\ntables: [", "INVALID_YAML")]
    [TestCase("spec_version: '9.0'\ntables: {}", "UNSUPPORTED_VERSION")]
    [TestCase("spec_version: '1.0'\ntables: { t: { fields: { id: { ref: missing.id } } } }", "UNKNOWN_REFERENCE_TABLE")]
    [TestCase("spec_version: '1.0'\ntables: { t: { fields: { id: { type: unknown } } } }", "INVALID_FIELD_TYPE")]
    public async Task InvalidSpecificationReportsFileCodeAndYamlPath(string yaml, string code)
    {
        var file = Write("invalid.yaml", yaml);
        var result = await Run("check");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(result.Output, Is.Empty);
        Assert.That(result.Error, Does.Contain(file).And.Contain(code).And.Contain("$"));
    }

    [Test]
    public async Task SourcePositionAndAllowedKeysArePrinted()
    {
        Write("shop.yaml", Valid + "\ngeneration: { output: { sql: { dialect: postgresql, styl: insert } } }");
        var result = await Run("check");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(result.Error, Does.Contain("строка 6").And.Contain("столбец").And.Contain("styl")
            .And.Contain("Допустимые параметры:"));
    }

    [TestCase("generation: { mode: unknown }")]
    [TestCase("generation: { rows: { absent: 5 } }")]
    [TestCase("generation: { seed: text }")]
    public async Task InvalidGenerationOptionsAreRejected(string generation)
    {
        Write("shop.yaml", Valid + "\n" + generation);
        var result = await Run("check");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(result.Error, Does.Contain("$.generation"));
    }

    [Test]
    public async Task CheckDoesNotRequireGeneratorSupport()
    {
        Write("shop.yaml", Valid + "\ngeneration: { mode: anomalies, output: { sql: { dialect: postgresql, style: script } } }");
        var result = await Run("check");
        Assert.That(result.Code, Is.Zero, result.Error);
    }

    [Test]
    public async Task RulesAreValidatedWithoutGeneratingRows()
    {
        Write("shop.yaml", """
            spec_version: '1.0'
            tables:
              customers:
                fields:
                  id: { type: integer }
                rules:
                  - expr: missing > 0
            """);
        var result = await Run("check");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(result.Error, Does.Contain("INVALID_CEL").And.Contain("rules"));
    }

    [Test]
    public async Task InvalidEncodingReturnsTwo()
    {
        File.WriteAllBytes(Path.Combine(directory, "invalid.yaml"), [0xff, 0xff, 0x80]);
        var result = await Run("check");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(result.Error, Does.Contain("кодировка"));
    }

    [Test]
    public async Task DirectoryInsteadOfFileReturnsTwo()
    {
        var result = await Run("check", directory);
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(result.Error, Does.Contain(directory));
    }

    [Test]
    public async Task CheckCannotBeCombinedWithGenerate()
    {
        Write("shop.yaml", Valid);
        var result = await Run("check", "shop.yaml", "generate");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(result.Output, Is.Empty);
    }

    private string Write(string name, string content)
    {
        var file = Path.Combine(directory, name);
        File.WriteAllText(file, content, new UTF8Encoding(false));
        return file;
    }

    private async Task<(int Code, string Output, string Error)> Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        using var provider = CliTestHost.Create(output, error, directory);
        var code = await provider.GetRequiredService<CliApplication>().RunAsync(args);
        return (code, output.ToString(), error.ToString());
    }
}
