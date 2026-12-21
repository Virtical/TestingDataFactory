using System.CommandLine;
using System.Globalization;

namespace TestingDataFactory.CLI.Parsing;

internal static class CliOptions
{
    public static Argument<string?> Specification(bool required) => new("spec.yaml")
    {
        Description = required ? "Путь к YAML-спецификации." : "Путь к YAML; без пути выбирается единственный YAML-файл текущего каталога.",
        Arity = required ? ArgumentArity.ExactlyOne : ArgumentArity.ZeroOrOne
    };

    public static void AddGenerationOptions(Command command, string outputOption)
    {
        var seed = new Option<int?>("--seed")
        {
            Description = "Seed данных (Int32); при отсутствии выбирается ядром.",
            CustomParser = result =>
            {
                if (result.Tokens.Count == 0) return null;
                if (int.TryParse(result.Tokens[0].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
                    return value;
                result.AddError("Параметр --seed должен быть целым числом от -2147483648 до 2147483647.");
                return null;
            }
        };
        command.Options.Add(seed);
        command.Options.Add(new Option<string[]>("--rows")
        {
            Description = "Количество строк: таблица=число. Флаг можно повторять для разных таблиц.",
            AllowMultipleArgumentsPerToken = false,
            Arity = ArgumentArity.OneOrMore
        });
        command.Options.Add(Choice("--mode", "Режим генерации; по умолчанию valid.", "valid", "edge_cases", "anomalies"));
        command.Options.Add(Value("--locale", "Локаль верхнего уровня спецификации."));
        command.Options.Add(Choice("--format", "Формат вывода из YAML либо CSV по умолчанию.", "csv", "json", "sql"));
        command.Options.Add(Value("--delimiter", "Разделитель CSV; по умолчанию запятая."));
        command.Options.Add(Choice("--dialect", "Диалект SQL; в MVP только PostgreSQL.", "postgresql"));
        command.Options.Add(Choice("--style", "Стиль SQL; по умолчанию insert.", "insert", "script"));
        command.Options.Add(Value(outputOption, "Каталог данных; по умолчанию текущий."));
    }

    public static Option<string?> Value(string name, string description, bool recursive = false)
    {
        var option = new Option<string?>(name) { Description = description, Recursive = recursive };
        return option;
    }

    public static Option<string?> Choice(string name, string description, params string[] choices)
    {
        var option = Value(name, description);
        option.AcceptOnlyFromAmong(choices);
        return option;
    }

    public static void AddForce(Command command)
    {
        var option = new Option<bool>("--force") { Description = "Разрешить замену файлов результата." };
        command.Options.Add(option);
    }

    public static void RejectDuplicates(Option option) => option.Validators.Add(result =>
    {
        if (result.IdentifierTokenCount > 1)
            result.AddError($"Параметр {option.Name} нельзя указывать несколько раз.");
    });
}
