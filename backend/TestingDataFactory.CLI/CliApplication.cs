using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using System.Globalization;
using System.Reflection;
using SpecificationFormat = TestingDataFactory.Core.Specifications.SpecificationFormat;

namespace TestingDataFactory.CLI;

internal sealed class CliApplication(Func<ParseResult, CancellationToken, Task<int>>? handler = null)
{
    public async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error,
        CancellationToken cancellationToken = default)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
        var verbose = false;
        try
        {
            var verboseOption = new Option<bool>("--verbose")
            {
                Description = "Показать технические сведения об ошибках.", Recursive = true
            };
            var root = CliCommands.Create(handler ?? NotImplementedAsync, verboseOption);
            root.Options.OfType<VersionOption>().Single().Action = new VersionAction();
            var parsed = root.Parse(args, new ParserConfiguration { ResponseFileTokenReplacer = null });
            verbose = parsed.GetValue(verboseOption);
            if (parsed.Action is not HelpAction && parsed.Errors.Count > 0)
            {
                foreach (var parseError in parsed.Errors)
                    error.WriteLine($"Ошибка аргументов: {parseError.Message}");
                return ExitCodes.InvalidInput;
            }
            cancellationToken.ThrowIfCancellationRequested();
            return await parsed.InvokeAsync(new InvocationConfiguration
            {
                Output = output, Error = error, EnableDefaultExceptionHandler = false
            }, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            error.WriteLine("Операция отменена.");
            return ExitCodes.Cancelled;
        }
        catch (Exception exception)
        {
            // Исключения интеграций могут содержать секреты; их сообщения не выводятся.
            error.WriteLine("Не удалось выполнить команду из-за внутренней ошибки.");
            if (verbose)
            {
                error.WriteLine($"Тип ошибки: {exception.GetType().FullName}");
                error.WriteLine(exception.StackTrace);
            }
            return ExitCodes.Failure;
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    private static Task<int> NotImplementedAsync(ParseResult result, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        result.InvocationConfiguration.Error.WriteLine(
            $"Команда '{result.CommandResult.Command.Name}' пока не реализована. Доступна справка --help.");
        return Task.FromResult(ExitCodes.Failure);
    }

    private sealed class VersionAction : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult)
        {
            var version = typeof(CliApplication).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion.Split('+')[0] ?? "неизвестна";
            parseResult.InvocationConfiguration.Output.WriteLine($"DataForge {version}");
            parseResult.InvocationConfiguration.Output.WriteLine(
                $"Поддерживаемые версии spec_version: {string.Join(", ", SpecificationFormat.SupportedVersions)}");
            return ExitCodes.Success;
        }
    }
}
