using System.CommandLine;
using System.CommandLine.Help;
using System.Globalization;

namespace TestingDataFactory.CLI;

internal static class CliCommands
{
    public static RootCommand Create(Func<ParseResult, CancellationToken, Task<int>> handler, Option<bool> verbose)
    {
        var root = new RootCommand("DataForge — генерация и проверка синтетических тестовых данных.");
        root.Options.OfType<HelpOption>().Single().Description = "Показать справку по команде.";
        root.Options.Add(verbose);
        root.Options.Add(Value("--config", "Путь к JSON-файлу настроек.", recursive: true));

        var generate = new Command("generate", "Создать данные по YAML-спецификации (обработчик пока не реализован).");
        generate.Arguments.Add(Specification(required: false));
        AddGenerationOptions(generate, "--out");
        AddForce(generate);

        var check = new Command("check", "Проверить саму спецификацию без данных (обработчик пока не реализован).");
        check.Arguments.Add(Specification(required: false));

        var validate = new Command("validate", "Проверить данные CSV/JSON (обработчик пока не реализован).");
        validate.Arguments.Add(Specification(required: true));
        validate.Arguments.Add(new Argument<string>("данные") { Description = "Файл JSON/CSV или каталог CSV." });
        validate.Options.Add(Value("--report", "Сохранить JSON-отчёт в файл."));
        validate.Options.Add(Value("--delimiter", "Разделитель входного CSV; по умолчанию запятая."));
        validate.Options.Add(new Option<bool>("--strict") { Description = "Считать предупреждения ошибками." });
        AddForce(validate);

        var prompt = new Command("from-prompt", "Создать YAML через ИИ-модель (обработчик пока не реализован).");
        prompt.Arguments.Add(new Argument<string>("описание") { Description = "Текстовое описание данных." });
        prompt.Options.Add(Value("--out", "Файл YAML; по умолчанию specification.yaml."));
        prompt.Options.Add(Choice("--ai", "Профиль ИИ-модели.", "remote", "local"));
        prompt.Options.Add(new Option<bool>("--generate") { Description = "Также сгенерировать данные по созданному YAML." });
        AddGenerationOptions(prompt, "--data-out");
        AddForce(prompt);

        var import = new Command("import-schema", "Создать YAML из схемы PostgreSQL (обработчик пока не реализован).");
        var connection = Value("--connection", "Имя профиля подключения из настроек; не строка подключения.");
        import.Validators.Add(result =>
        {
            if (string.IsNullOrWhiteSpace(result.GetValue(connection)))
                result.AddError("Обязательный параметр --connection не указан.");
        });
        import.Options.Add(connection);
        import.Options.Add(Value("--schema", "Схема PostgreSQL; по умолчанию public."));
        import.Options.Add(Value("--out", "Файл YAML; по умолчанию specification.yaml."));
        AddForce(import);

        foreach (var command in new[] { generate, check, validate, prompt, import })
        {
            command.Validators.Add(result =>
            {
                foreach (var argument in command.Arguments)
                foreach (var token in result.GetResult(argument)?.Tokens ?? [])
                    if (token.Value.StartsWith("--", StringComparison.Ordinal))
                        result.AddError($"Нераспознанный параметр '{token.Value}'. Для пути с таким именем используйте префикс './'.");
            });
            command.SetAction(handler);
            root.Subcommands.Add(command);
        }
        root.SetAction(result =>
        {
            result.InvocationConfiguration.Error.WriteLine("Укажите команду. Справка: dataforge --help.");
            return ExitCodes.InvalidInput;
        });
        foreach (var option in root.Options.Concat(root.Subcommands.SelectMany(command => command.Options)))
            if (option.Name != "--rows") RejectDuplicates(option);
        return root;
    }

    private static Argument<string?> Specification(bool required) => new("spec.yaml")
    {
        Description = required ? "Путь к YAML-спецификации." : "Путь к YAML; без пути выбирается единственный YAML-файл текущего каталога.",
        Arity = required ? ArgumentArity.ExactlyOne : ArgumentArity.ZeroOrOne
    };

    private static void AddGenerationOptions(Command command, string outputOption)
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

    private static Option<string?> Value(string name, string description, bool recursive = false)
    {
        var option = new Option<string?>(name) { Description = description, Recursive = recursive };
        return option;
    }

    private static Option<string?> Choice(string name, string description, params string[] choices)
    {
        var option = Value(name, description);
        option.AcceptOnlyFromAmong(choices);
        return option;
    }

    private static void AddForce(Command command)
    {
        var option = new Option<bool>("--force") { Description = "Разрешить замену файлов результата." };
        command.Options.Add(option);
    }

    private static void RejectDuplicates(Option option) => option.Validators.Add(result =>
    {
        if (result.IdentifierTokenCount > 1)
            result.AddError($"Параметр {option.Name} нельзя указывать несколько раз.");
    });
}
