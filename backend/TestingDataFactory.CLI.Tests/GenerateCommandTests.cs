using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace TestingDataFactory.CLI.Tests;

[TestFixture]
public sealed class GenerateCommandTests
{
    private string directory = null!;
    private const string Specification = """
        spec_version: '1.0'
        tables:
          customers:
            fields:
              id: { type: integer, min: 1, max: 10000, primary: true }
              age: { type: integer, min: 18, max: 65 }
        """;

    [SetUp]
    public void SetUp()
    {
        directory = Directory.CreateTempSubdirectory("dataforge-generate-").FullName;
        File.WriteAllText(Path.Combine(directory, "shop.yaml"), Specification);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(directory, recursive: true);

    [Test]
    public async Task DefaultCsvHas100RowsAndPrintsActualSeed()
    {
        var result = await Run("generate", "--seed", "42");
        Assert.That(result.Code, Is.Zero, result.Error);
        Assert.That(result.Output, Does.Contain("Seed: 42"));
        Assert.That(result.Error, Does.Contain("Выбрана спецификация"));
        Assert.That(File.ReadAllLines(Path.Combine(directory, "0001-customers.csv")), Has.Length.EqualTo(101));
    }

    [Test]
    public async Task SameSeedProducesSameTypedValuesAcrossCsvAndJson()
    {
        var csv = await Run("generate", "--seed", "42", "--rows", "customers=5", "--out", "csv");
        var json = await Run("generate", "--seed", "42", "--rows", "customers=5", "--format", "json", "--out", "json");
        var repeated = await Run("generate", "--seed", "42", "--rows", "customers=5", "--format", "json", "--out", "again");
        Assert.That(new[] { csv.Code, json.Code, repeated.Code }, Is.All.Zero, csv.Error + json.Error + repeated.Error);
        var jsonBytes = File.ReadAllBytes(Path.Combine(directory, "json", "dataset.json"));
        Assert.That(jsonBytes, Is.EqualTo(File.ReadAllBytes(Path.Combine(directory, "again", "dataset.json"))));
        using var document = JsonDocument.Parse(jsonBytes);
        var expected = File.ReadAllLines(Path.Combine(directory, "csv", "0001-customers.csv")).Skip(1)
            .Select(line => line.Split(',').Select(int.Parse).ToArray()).ToArray();
        var actual = document.RootElement.GetProperty("customers").EnumerateArray()
            .Select(row => new[] { row.GetProperty("id").GetInt32(), row.GetProperty("age").GetInt32() }).ToArray();
        Assert.That(actual, Is.EqualTo(expected));
    }

    [Test]
    public async Task FlagsOverrideYamlAndPreserveZeroRows()
    {
        File.AppendAllText(Path.Combine(directory, "shop.yaml"), "\ngeneration: { seed: 1, rows: { customers: 9 }, output: { csv: { delimiter: ';' } } }");
        var result = await Run("generate", "--seed", "42", "--rows", "customers=0", "--out", "out");
        Assert.That(result.Code, Is.Zero, result.Error);
        Assert.That(result.Output, Does.Contain("Seed: 42"));
        Assert.That(File.ReadAllLines(Path.Combine(directory, "out", "0001-customers.csv")), Is.EqualTo(new[] { "id;age" }));
    }

    [Test]
    public async Task ConflictDoesNotOverwriteAndForceOnlyReplacesResults()
    {
        Directory.CreateDirectory(Path.Combine(directory, "out"));
        var csvPath = Path.Combine(directory, "out", "0001-customers.csv");
        File.WriteAllText(csvPath, "original");
        File.WriteAllText(Path.Combine(directory, "out", "keep.txt"), "keep");
        var conflict = await Run("generate", "--out", "out");
        Assert.That(conflict.Code, Is.EqualTo(1));
        Assert.That(conflict.Error, Does.Contain("--force"));
        Assert.That(File.ReadAllText(csvPath), Is.EqualTo("original"));
        var force = await Run("generate", "--out", "out", "--force");
        Assert.That(force.Code, Is.Zero, force.Error);
        Assert.That(File.ReadAllText(csvPath), Does.StartWith("id,age"));
        Assert.That(File.ReadAllText(Path.Combine(directory, "out", "keep.txt")), Is.EqualTo("keep"));
        Assert.That(Directory.GetDirectories(Path.Combine(directory, "out")), Is.Empty);
    }

    [TestCase("--rows", "customers=-1")]
    [TestCase("--rows", "missing=3")]
    [TestCase("--mode", "anomalies")]
    [TestCase("--format", "sql")]
    [TestCase("--locale", "unsupported_locale")]
    [TestCase("--delimiter", "ab")]
    public async Task InvalidOrUnsupportedParametersDoNotCreateOutput(string option, string value)
    {
        var result = await Run("generate", option, value, "--out", "out");
        Assert.That(result.Code, Is.EqualTo(2), result.Error);
        Assert.That(Directory.Exists(Path.Combine(directory, "out")), Is.False);
    }

    [Test]
    public async Task DuplicateRowOverrideAndIncompatibleFormatFlagsAreRejected()
    {
        var duplicate = await Run("generate", "--rows", "customers=1", "--rows", "customers=2");
        var incompatible = await Run("generate", "--format", "json", "--delimiter", ";");
        Assert.That(duplicate.Code, Is.EqualTo(2));
        Assert.That(incompatible.Code, Is.EqualTo(2));
    }

    [Test]
    public async Task MultiTableCsvIncludesEveryTable()
    {
        File.AppendAllText(Path.Combine(directory, "shop.yaml"), "\n  products:\n    fields:\n      id: { type: integer }\n");
        var result = await Run("generate", "--rows", "customers=2", "--rows", "products=3", "--out", "out");
        Assert.That(result.Code, Is.Zero, result.Error);
        Assert.That(File.ReadAllLines(Path.Combine(directory, "out", "0001-customers.csv")), Has.Length.EqualTo(3));
        Assert.That(File.ReadAllLines(Path.Combine(directory, "out", "0002-products.csv")), Has.Length.EqualTo(4));
    }

    [Test]
    public async Task ForceCannotOverwriteInputSpecification()
    {
        var source = Path.Combine(directory, "dataset.json");
        File.WriteAllText(source, Specification);
        var result = await Run("generate", "dataset.json", "--format", "json", "--force");
        Assert.That(result.Code, Is.EqualTo(1));
        Assert.That(result.Error, Does.Contain("входную спецификацию"));
        Assert.That(File.ReadAllText(source), Is.EqualTo(Specification));
        Assert.That(Directory.GetDirectories(directory), Is.Empty);
    }

    [Test]
    public async Task MultiFileConflictDoesNotPublishPartialDataset()
    {
        File.AppendAllText(Path.Combine(directory, "shop.yaml"), "\n  products:\n    fields:\n      id: { type: integer }\n");
        var output = Directory.CreateDirectory(Path.Combine(directory, "out")).FullName;
        File.WriteAllText(Path.Combine(output, "0002-products.csv"), "original");
        var result = await Run("generate", "--out", "out");
        Assert.That(result.Code, Is.EqualTo(1));
        Assert.That(File.Exists(Path.Combine(output, "0001-customers.csv")), Is.False);
        Assert.That(File.ReadAllText(Path.Combine(output, "0002-products.csv")), Is.EqualTo("original"));
        Assert.That(Directory.GetDirectories(output), Is.Empty);
    }

    [Test]
    public async Task LocaleFlagMatchesDocumentLocaleAndPreservesExplicitFieldLocale()
    {
        var source = """
            spec_version: '1.0'
            locale: ru_RU
            tables:
              customers:
                fields:
                  name: { generator: person.full_name }
                  explicit: { generator: person.full_name, locale: ru_RU }
            """;
        File.WriteAllText(Path.Combine(directory, "shop.yaml"), source);
        var actual = await Run("generate", "shop.yaml", "--locale", "en_US", "--seed", "42", "--format", "json", "--out", "actual");
        var localeIndex = source.IndexOf("locale: ru_RU", StringComparison.Ordinal);
        var changed = source.Remove(localeIndex, "locale: ru_RU".Length).Insert(localeIndex, "locale: en_US");
        File.WriteAllText(Path.Combine(directory, "expected.yaml"), changed);
        var expected = await Run("generate", "expected.yaml", "--seed", "42", "--format", "json", "--out", "expected");
        Assert.That(actual.Code, Is.Zero, actual.Error);
        Assert.That(expected.Code, Is.Zero, expected.Error);
        Assert.That(File.ReadAllBytes(Path.Combine(directory, "actual", "dataset.json")),
            Is.EqualTo(File.ReadAllBytes(Path.Combine(directory, "expected", "dataset.json"))));
        Assert.That(File.ReadAllText(Path.Combine(directory, "shop.yaml")), Is.EqualTo(source));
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
