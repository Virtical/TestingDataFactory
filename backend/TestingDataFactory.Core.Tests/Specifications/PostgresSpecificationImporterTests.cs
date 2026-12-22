using NUnit.Framework;
using TestingDataFactory.Core.SchemaImport;
using TestingDataFactory.Core.Specifications;

namespace TestingDataFactory.Core.Tests.Specifications;

public sealed class PostgresSpecificationImporterTests
{
    private readonly PostgresSpecificationImporter importer = new();
    private static DatabaseConstraint Key(string kind, params string[] columns) => new("key", kind, columns, null, null, []);
    private static DatabaseConstraint Ref(string table, string column, string target, string targetColumn, string schema = "public") =>
        new(table + "_fk", "f", [column], schema, target, [targetColumn]);

    [Test]
    public void ImportsKeysTypesAndAgreedNullRates()
    {
        var metadata = new DatabaseSchema("public", [
            new("customers", [new("id", "pg_catalog", "int8", true), new("name", "pg_catalog", "varchar", true, 40),
                new("note", "pg_catalog", "text", false)], [Key("p", "id"), Key("u", "name")]),
            new("orders", [new("id", "pg_catalog", "uuid", true), new("customer_id", "pg_catalog", "int8", false),
                new("price", "pg_catalog", "numeric", true, Scale: 2, Precision: 5)], [Key("p", "id"), Ref("orders", "customer_id", "customers", "id")])
        ]);
        var imported = importer.Import(metadata);
        Assert.That(imported.IsSuccess, Is.True, string.Join("; ", imported.Diagnostics));
        var parser = new SpecificationParser();
        var validation = parser.Validate(parser.Parse(imported.Yaml!).Specification!);
        Assert.That(validation.IsSuccess, Is.True);
        var customer = validation.Specification!.Tables["customers"].Fields;
        Assert.That(customer["id"].Primary, Is.True);
        Assert.That(customer["id"].NullRate, Is.Zero);
        Assert.That(customer["name"].Unique, Is.True);
        Assert.That(customer["name"].MaxLength, Is.EqualTo(40));
        Assert.That(customer["note"].NullRate, Is.EqualTo(0.1m));
        var order = validation.Specification.Tables["orders"].Fields;
        Assert.That(order["customer_id"].Reference!.Table, Is.EqualTo("customers"));
        Assert.That(order["customer_id"].NullRate, Is.EqualTo(0.1m));
        Assert.That(order["price"].Scale, Is.EqualTo(2));
        Assert.That(order["price"].Min, Is.EqualTo(-999.99m));
        Assert.That(order["price"].Max, Is.EqualTo(999.99m));
    }

    [Test]
    public void UnknownTypeFallsBackToStringAndWarns()
    {
        var imported = importer.Import(new("public", [new("t", [new("value", "public", "custom_type", false)], [])]));
        Assert.That(imported.IsSuccess, Is.True);
        Assert.That(imported.Warnings.Single(), Does.Contain("t.value").And.Contain("custom_type").And.Contain("string"));
        Assert.That(new SpecificationParser().Parse(imported.Yaml!).IsSuccess, Is.True);
    }

    [TestCase("p")]
    [TestCase("u")]
    [TestCase("f")]
    public void CompositeConstraintsAreRejected(string kind)
    {
        var result = importer.Import(new("public", [new("t", [new("a", "pg_catalog", "int4", true),
            new("b", "pg_catalog", "int4", true)], [Key(kind, "a", "b")])]));
        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Yaml, Is.Null);
        Assert.That(result.Diagnostics.Select(d => d.Code), Does.Contain("UNSUPPORTED_DATABASE_CONSTRAINT"));
    }

    [Test]
    public void ExternalReferencesAndConditionalUniqueIndexesAreRejected()
    {
        var result = importer.Import(new("public", [new("t", [new("a", "pg_catalog", "int4", true)],
            [Ref("t", "a", "other", "id", "outside"), Key("u", "a") with { Conditional = true }])]));
        Assert.That(result.Diagnostics.Select(d => d.Code), Does.Contain("UNSUPPORTED_DATABASE_REFERENCE")
            .And.Contain("UNSUPPORTED_DATABASE_CONSTRAINT"));
    }

    [Test]
    public void ReferenceCyclesAreRejectedBySharedValidator()
    {
        var result = importer.Import(new("public", [
            new("a", [new("id", "pg_catalog", "int4", true)], [Ref("a", "id", "b", "id")]),
            new("b", [new("id", "pg_catalog", "int4", true)], [Ref("b", "id", "a", "id")]) ]));
        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Diagnostics.Select(d => d.Code), Does.Contain("REFERENCE_CYCLE"));
    }

    [Test]
    public void NamesAreQuotedAndOutputIsDeterministic()
    {
        var metadata = new DatabaseSchema("public", [new("a: table", [new("true", "pg_catalog", "bool", false)], [])]);
        var first = importer.Import(metadata);
        Assert.That(first.IsSuccess, Is.True, string.Join("; ", first.Diagnostics));
        Assert.That(first.Yaml, Is.EqualTo(importer.Import(metadata).Yaml));
        Assert.That(new SpecificationParser().Parse(first.Yaml!).IsSuccess, Is.True);
    }

    [Test]
    public void EmptySchemaFailsWithDiagnostic()
    {
        var result = importer.Import(new("empty", []));
        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Diagnostics.Single().Code, Is.EqualTo("EMPTY_DATABASE_SCHEMA"));
    }

    [Test]
    public void ForeignKeyPreservesItsOwnColumnLength()
    {
        var metadata = new DatabaseSchema("public", [
            new("parents", [new("code", "pg_catalog", "varchar", true, 100)], [Key("u", "code")]),
            new("children", [new("code", "pg_catalog", "varchar", true, 12)], [Ref("children", "code", "parents", "code")])]);
        var result = importer.Import(metadata);
        Assert.That(result.IsSuccess, Is.True, string.Join("; ", result.Diagnostics));
        var parser = new SpecificationParser();
        var validated = parser.Validate(parser.Parse(result.Yaml!).Specification!);
        Assert.That(validated.Specification!.Tables["children"].Fields["code"].MaxLength, Is.EqualTo(12));
    }
}
