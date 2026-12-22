using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.Core.SchemaImport;
using TestingDataFactory.Core.Specifications;

namespace TestingDataFactory.CLI.Tests;

[TestFixture]
public sealed class ImportSchemaCommandTests
{
    private string directory = null!;
    [SetUp] public void SetUp() => directory = Directory.CreateTempSubdirectory("dataforge-import-command-").FullName;
    [TearDown] public void TearDown() => Directory.Delete(directory, recursive: true);

    [Test]
    public async Task ImportsValidYamlWithDefaultsAndUsesProfileName()
    {
        var reader = new FakeReader();
        var result = await Run(reader, "import-schema", "--connection", "dev");
        Assert.That(result.Code, Is.Zero, result.Error);
        Assert.That(reader.Profile, Is.EqualTo("dev"));
        Assert.That(reader.Schema, Is.EqualTo("public"));
        var file = Path.Combine(directory, "specification.yaml");
        Assert.That(result.Output, Does.Contain(file));
        var parsed = new SpecificationParser().Parse(File.ReadAllText(file));
        Assert.That(parsed.IsSuccess, Is.True);
    }

    [Test]
    public async Task ForceIsRequiredAndWarningsArePrinted()
    {
        var file = Path.Combine(directory, "schema.yaml");
        File.WriteAllText(file, "original");
        var reader = new FakeReader { ColumnType = "jsonb" };
        var denied = await Run(reader, "import-schema", "--connection", "dev", "--out", "schema.yaml");
        Assert.That(denied.Code, Is.EqualTo(1));
        Assert.That(File.ReadAllText(file), Is.EqualTo("original"));
        var forced = await Run(reader, "import-schema", "--connection", "dev", "--out", "schema.yaml", "--force");
        Assert.That(forced.Code, Is.Zero, forced.Error);
        Assert.That(forced.Error, Does.Contain("Предупреждение").And.Contain("jsonb"));
        Assert.That(File.ReadAllText(file), Does.Contain("spec_version"));
    }

    [Test]
    public async Task UnrepresentableSchemaDoesNotOverwriteExistingFileEvenWithForce()
    {
        File.WriteAllText(Path.Combine(directory, "specification.yaml"), "original");
        var result = await Run(new FakeReader { Composite = true }, "import-schema", "--connection", "dev", "--force");
        Assert.That(result.Code, Is.EqualTo(2));
        Assert.That(result.Error, Does.Contain("UNSUPPORTED_DATABASE_CONSTRAINT"));
        Assert.That(File.ReadAllText(Path.Combine(directory, "specification.yaml")), Is.EqualTo("original"));
    }

    [Test]
    public async Task HelpDoesNotReadDatabase()
    {
        var reader = new FakeReader();
        var result = await Run(reader, "import-schema", "--help");
        Assert.That(result.Code, Is.Zero);
        Assert.That(reader.Profile, Is.Null);
    }

    private async Task<(int Code, string Output, string Error)> Run(FakeReader reader, params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        using var provider = CliTestHost.Create(output, error, directory,
            configure: services => services.AddSingleton<IDatabaseSchemaReader>(reader));
        var code = await provider.GetRequiredService<CliApplication>().RunAsync(args);
        return (code, output.ToString(), error.ToString());
    }

    private sealed class FakeReader : IDatabaseSchemaReader
    {
        public string? Profile { get; private set; }
        public string? Schema { get; private set; }
        public string ColumnType { get; init; } = "int4";
        public bool Composite { get; init; }
        public Task<DatabaseSchema> ReadAsync(string connectionProfile, string schema, CancellationToken token)
        {
            Profile = connectionProfile;
            Schema = schema;
            return Task.FromResult(new DatabaseSchema(schema, [new("t", [new("id", "pg_catalog", ColumnType, true)],
                Composite ? [new("composite", "p", ["id", "another"], null, null, [])] : [])]));
        }
    }
}
