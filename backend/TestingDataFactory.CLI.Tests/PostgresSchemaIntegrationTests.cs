using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NUnit.Framework;
using TestingDataFactory.Core.Specifications;

namespace TestingDataFactory.CLI.Tests;

[TestFixture]
[NonParallelizable]
public sealed class PostgresSchemaIntegrationTests
{
    [Test]
    [Explicit("Требуется отдельная тестовая PostgreSQL в DATAFORGE_TEST_POSTGRES_CONNECTION.")]
    public async Task ImportsRealPostgresCatalogThroughCli()
    {
        var connectionString = Environment.GetEnvironmentVariable("DATAFORGE_TEST_POSTGRES_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Ignore("Не задана тестовая PostgreSQL.");
        var schema = "dataforge_import_" + Guid.NewGuid().ToString("N");
        var directory = Directory.CreateTempSubdirectory("dataforge-postgres-").FullName;
        const string variable = "DATAFORGE_CONNECTIONS__integration__CONNECTIONSTRING";
        var previous = Environment.GetEnvironmentVariable(variable);
        await using var dataSource = NpgsqlDataSource.Create(connectionString!);
        try
        {
            await using (var setup = dataSource.CreateCommand($"""
                CREATE SCHEMA "{schema}";
                CREATE TABLE "{schema}".parents (id bigint PRIMARY KEY, code varchar(12) NOT NULL);
                CREATE UNIQUE INDEX parents_code_idx ON "{schema}".parents(code);
                CREATE TABLE "{schema}".children (id uuid PRIMARY KEY,
                    parent_code varchar(12) REFERENCES "{schema}".parents(code),
                    amount numeric(5,2) NOT NULL, extra jsonb);
                """)) await setup.ExecuteNonQueryAsync();
            Environment.SetEnvironmentVariable(variable, connectionString);
            using var output = new StringWriter();
            using var error = new StringWriter();
            using var provider = CliTestHost.Create(output, error, directory);
            var code = await provider.GetRequiredService<CliApplication>().RunAsync(
                ["import-schema", "--connection", "integration", "--schema", schema]);
            Assert.That(code, Is.Zero, error.ToString());
            Assert.That(error.ToString(), Does.Contain("jsonb"));
            var parser = new SpecificationParser();
            var parsed = parser.Parse(await File.ReadAllTextAsync(Path.Combine(directory, "specification.yaml")));
            var validated = parser.Validate(parsed.Specification!);
            Assert.That(validated.IsSuccess, Is.True);
            var tables = validated.Specification!.Tables;
            Assert.That(tables["parents"].Fields["id"].Primary, Is.True);
            Assert.That(tables["parents"].Fields["code"].Unique, Is.True);
            Assert.That(tables["parents"].Fields["code"].NullRate, Is.Zero);
            Assert.That(tables["children"].Fields["parent_code"].Reference!.Field, Is.EqualTo("code"));
            Assert.That(tables["children"].Fields["parent_code"].NullRate, Is.EqualTo(0.1m));
            Assert.That(tables["children"].Fields["amount"].Max, Is.EqualTo(999.99m));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, previous);
            try
            {
                await using var cleanup = dataSource.CreateCommand($"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE");
                await cleanup.ExecuteNonQueryAsync();
            }
            finally { Directory.Delete(directory, recursive: true); }
        }
    }
}
