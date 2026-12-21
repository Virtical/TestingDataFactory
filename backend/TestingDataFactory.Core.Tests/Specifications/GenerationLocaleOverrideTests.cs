using NUnit.Framework;
using TestingDataFactory.Core.Specifications;
using TestingDataFactory.Core.Specifications.Model;

namespace TestingDataFactory.Core.Tests.Specifications;

public sealed class GenerationLocaleOverrideTests
{
    private const string Source = """
        spec_version: '1.0'
        locale: ru_RU
        types:
          british: { type: string, locale: en_GB }
          inherited: { type: british }
        tables:
          customers:
            fields:
              name: { generator: person.full_name }
              explicit: { generator: person.full_name, locale: ru_RU }
              typed: { type: inherited }
        generation: { seed: 42, rows: { customers: 5 } }
        """;

    [Test]
    public void OverridePreservesExplicitFieldAndTypeLocalesWithoutMutatingParsedSpecification()
    {
        var parser = new SpecificationParser();
        var parsed = parser.Parse(Source).Specification!;
        var changed = parser.ValidateGenerationOptions(parsed, new GenerationOverrides(Locale: "en_US"));
        Assert.That(changed.IsSuccess, Is.True, string.Join("; ", changed.Diagnostics));
        Assert.That(changed.Specification!.Locale, Is.EqualTo("en_US"));
        var fields = changed.Specification.Tables["customers"].Fields;
        Assert.That(fields["name"].Locale, Is.EqualTo("en_US"));
        Assert.That(fields["explicit"].Locale, Is.EqualTo("ru_RU"));
        Assert.That(fields["typed"].Locale, Is.EqualTo("en_GB"));
        Assert.That(parsed.Locale, Is.EqualTo("ru_RU"));
        Assert.That(parser.ValidateGenerationOptions(parsed).Specification!.Tables["customers"].Fields["name"].Locale,
            Is.EqualTo("ru_RU"));
    }

    [Test]
    public void GeneratedRowsMatchSpecificationWithSameTopLevelLocale()
    {
        var parser = new SpecificationParser();
        var original = parser.Parse(Source).Specification!;
        // Используем явную замену только корневого значения, сохраняя настройки поля.
        var yaml = Source.Remove(Source.IndexOf("locale: ru_RU", StringComparison.Ordinal), "locale: ru_RU".Length)
            .Insert(Source.IndexOf("locale: ru_RU", StringComparison.Ordinal), "locale: en_US");
        var expected = parser.Parse(yaml).Specification!;
        var actualRows = parser.Generate(original, new GenerationOverrides(Locale: "en_US")).Rows!.Select(row => row.Values.Values.ToArray()).ToArray();
        var expectedRows = parser.Generate(expected).Rows!.Select(row => row.Values.Values.ToArray()).ToArray();
        Assert.That(actualRows, Is.EqualTo(expectedRows));
    }

    [TestCase("")]
    [TestCase("unsupported_locale")]
    public void UnsupportedOverrideProducesDiagnostic(string locale)
    {
        var parser = new SpecificationParser();
        var parsed = parser.Parse(Source).Specification!;
        var result = parser.Generate(parsed, new GenerationOverrides(Locale: locale));
        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Diagnostics.Select(d => d.Code), Does.Contain("UNSUPPORTED_LOCALE"));
    }
}
