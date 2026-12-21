using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using System.Globalization;
using TestingDataFactory.CLI.Infrastructure;
using TestingDataFactory.CLI.Parsing;
using TestingDataFactory.CLI.Configuration;

namespace TestingDataFactory.CLI;

internal sealed class CliApplication(CliRootCommandFactory commands, CommonCliOptions options, CliEnvironment environment,
    CliConfiguration configuration)
{
    public async Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ru-RU");
        var verbose = false;
        try
        {
            var root = commands.Create();
            var parsed = root.Parse(args, new ParserConfiguration { ResponseFileTokenReplacer = null });
            verbose = parsed.GetValue(options.Verbose);
            if (parsed.Action is not HelpAction && parsed.Errors.Count > 0)
            {
                foreach (var parseError in parsed.Errors)
                    environment.Error.WriteLine($"Ошибка аргументов: {parseError.Message}");
                return ExitCodes.InvalidInput;
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (parsed.Action is not HelpAction && parsed.CommandResult.Command != root)
                configuration.Load(parsed.GetValue(options.Config));
            return await parsed.InvokeAsync(new InvocationConfiguration
            {
                Output = environment.Output, Error = environment.Error, EnableDefaultExceptionHandler = false
            }, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            environment.Error.WriteLine("Операция отменена.");
            return ExitCodes.Cancelled;
        }
        catch (CliInputException exception)
        {
            environment.Error.WriteLine($"{exception.Path}: {exception.Message}");
            if (verbose && exception.InnerException is { } inner)
                environment.Error.WriteLine($"Тип ошибки: {inner.GetType().FullName}");
            return ExitCodes.InvalidInput;
        }
        catch (CliOutputException exception)
        {
            environment.Error.WriteLine($"{exception.Path}: {exception.Message}");
            if (verbose && exception.InnerException is { } inner)
                environment.Error.WriteLine($"Тип ошибки: {inner.GetType().FullName}");
            return ExitCodes.Failure;
        }
        catch (Exception exception)
        {
            // Исключения интеграций могут содержать секреты; их сообщения не выводятся.
            environment.Error.WriteLine("Не удалось выполнить команду из-за внутренней ошибки.");
            if (verbose)
            {
                environment.Error.WriteLine($"Тип ошибки: {exception.GetType().FullName}");
                environment.Error.WriteLine(exception.StackTrace);
            }
            return ExitCodes.Failure;
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

}
