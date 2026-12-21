using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using System.CommandLine;
using TestingDataFactory.CLI.Abstractions;
using TestingDataFactory.CLI.Commands.Check;

namespace TestingDataFactory.CLI.Tests;

[TestFixture]
public sealed class CommandArchitectureTests
{
    [Test]
    public async Task CheckBindsTypedRequestAndUsesItsResult()
    {
        CheckRequest? received = null;
        using var output = new StringWriter();
        using var error = new StringWriter();
        using var provider = CliTestHost.Create(output, error, handler: (request, _) =>
        {
            received = request;
            return Task.FromResult(new CheckResult("resolved.yaml", false, []));
        });
        var code = await provider.GetRequiredService<CliApplication>().RunAsync(["check", "requested.yaml"]);
        Assert.That(received, Is.EqualTo(new CheckRequest("requested.yaml")));
        Assert.That(code, Is.Zero);
        Assert.That(output.ToString(), Does.Contain("resolved.yaml"));
    }

    [Test]
    public async Task AdditionalCommandOnlyNeedsRegistration()
    {
        using var provider = CliTestHost.Create(TextWriter.Null, TextWriter.Null,
            configure: services => services.AddSingleton<ICliCommand, ProbeCommand>());
        var code = await provider.GetRequiredService<CliApplication>().RunAsync(["probe"]);
        Assert.That(code, Is.EqualTo(17));
    }

    [Test]
    public async Task RealHandlerReturnsDiagnosticsWithoutWritingToConsole()
    {
        var directory = Directory.CreateTempSubdirectory("dataforge-handler-").FullName;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "invalid.yaml"), "spec_version: '9.0'\ntables: {}");
            using var output = new StringWriter();
            using var error = new StringWriter();
            using var provider = CliTestHost.Create(output, error, directory);
            var handler = provider.GetRequiredService<ICommandHandler<CheckRequest, CheckResult>>();
            var result = await handler.HandleAsync(new CheckRequest(null), CancellationToken.None);
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Diagnostics.Select(d => d.Code), Does.Contain("UNSUPPORTED_VERSION"));
            Assert.That(output.ToString(), Is.Empty);
            Assert.That(error.ToString(), Is.Empty);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    private sealed class ProbeCommand : ICliCommand
    {
        public Command Create()
        {
            var command = new Command("probe");
            command.SetAction(_ => 17);
            return command;
        }
    }
}
