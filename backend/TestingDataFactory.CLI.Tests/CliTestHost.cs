using Microsoft.Extensions.DependencyInjection;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Commands.Check;

namespace TestingDataFactory.CLI.Tests;

internal static class CliTestHost
{
    public static ServiceProvider Create(TextWriter output, TextWriter error, string? workingDirectory = null,
        Func<CheckRequest, CancellationToken, Task<CheckResult>>? handler = null,
        Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddDataForgeCli(new CliEnvironment(workingDirectory ?? Directory.GetCurrentDirectory(), output, error));
        if (handler is not null)
            services.AddSingleton<ICommandHandler<CheckRequest, CheckResult>>(new FakeCheckHandler(handler));
        configure?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private sealed class FakeCheckHandler(Func<CheckRequest, CancellationToken, Task<CheckResult>> handler)
        : ICommandHandler<CheckRequest, CheckResult>
    {
        public Task<CheckResult> HandleAsync(CheckRequest request, CancellationToken cancellationToken) =>
            handler(request, cancellationToken);
    }
}
