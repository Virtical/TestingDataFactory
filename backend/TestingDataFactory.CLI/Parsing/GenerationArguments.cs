using System.CommandLine;
using System.Globalization;
using TestingDataFactory.CLI.Commands.Generate;
using TestingDataFactory.CLI.Infrastructure;
using TestingDataFactory.Core.Specifications.Model;

namespace TestingDataFactory.CLI.Parsing;

internal static class GenerationArguments
{
    public static GenerationParameters Read(ParseResult parsed)
    {
        var rows = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var item in parsed.GetValue<string[]>("--rows") ?? [])
        {
            var separator = item.LastIndexOf('=');
            if (separator <= 0 || !int.TryParse(item.AsSpan(separator + 1), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var count) || !rows.TryAdd(item[..separator], count))
                throw new CliInputException("--rows", "Укажите таблица=неотрицательное_число; каждую таблицу только один раз.");
        }
        var delimiter = parsed.GetValue<string?>("--delimiter");
        if (delimiter is not null && (delimiter.Length != 1 || delimiter[0] is '\0' or '\r' or '\n' or '"' || char.IsSurrogate(delimiter[0])))
            throw new CliInputException("--delimiter", "Укажите один символ, кроме кавычки, NUL и перевода строки.");
        GenerationMode? mode = parsed.GetValue<string?>("--mode") switch
        {
            "valid" => GenerationMode.Valid, "edge_cases" => GenerationMode.EdgeCases,
            "anomalies" => GenerationMode.Anomalies, _ => null
        };
        return new(parsed.GetValue<int?>("--seed"), rows, mode, parsed.GetValue<string?>("--locale"),
            parsed.GetValue<string?>("--format"), delimiter?[0], parsed.GetValue<string?>("--dialect"),
            parsed.GetValue<string?>("--style"));
    }
}
