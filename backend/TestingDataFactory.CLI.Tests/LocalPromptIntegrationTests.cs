using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestingDataFactory.Core.Specifications;

namespace TestingDataFactory.CLI.Tests;

[TestFixture]
[NonParallelizable]
public sealed class LocalPromptIntegrationTests
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task RealAdapterRepairsYamlOrRejectsRedirectWithoutFollowingIt(bool redirect)
    {
        var requests = new List<JsonElement>();
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.Sources.Clear();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        await using var app = builder.Build();
        app.MapPost("/v1/chat/completions", async (HttpContext context) =>
        {
            using var request = await JsonDocument.ParseAsync(context.Request.Body, cancellationToken: context.RequestAborted);
            requests.Add(request.RootElement.Clone());
            if (redirect) return Results.Redirect("https://example.invalid/chat/completions", permanent: false, preserveMethod: true);
            var yaml = requests.Count == 1 ? "spec_version: '9.0'\ntables: {}" : FromPromptCommandTests.ValidYaml;
            return Results.Json(new
            {
                id = "test", @object = "chat.completion", created = 0, model = "local-test",
                choices = new[] { new { index = 0, message = new { role = "assistant", content = yaml }, finish_reason = "stop" } },
                usage = new { prompt_tokens = 1, completion_tokens = 1, total_tokens = 2 }
            });
        });
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await app.StartAsync(timeout.Token);
        var directory = Directory.CreateTempSubdirectory("dataforge-local-model-").FullName;
        var savedEnvironment = new Dictionary<string, string?>();
        foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
            if (((string)entry.Key).StartsWith("DATAFORGE_AI", StringComparison.OrdinalIgnoreCase))
            {
                savedEnvironment[(string)entry.Key] = (string?)entry.Value;
                Environment.SetEnvironmentVariable((string)entry.Key, null);
            }
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "dataforge.cli.json"), JsonSerializer.Serialize(new
            {
                ai = new { local = new { baseUrl = app.Urls.Single() + "/v1", model = "local-test", requestTimeout = "00:00:05" } }
            }));
            using var output = new StringWriter();
            using var error = new StringWriter();
            using var provider = CliTestHost.Create(output, error, directory);
            var code = await provider.GetRequiredService<CliApplication>().RunAsync(
                ["from-prompt", "Создай пользователей", "--ai", "local"], timeout.Token);
            Assert.That(code, Is.EqualTo(redirect ? 1 : 0), error.ToString());
            Assert.That(requests.Count, Is.EqualTo(redirect ? 1 : 2));
            Assert.That(requests[0].TryGetProperty("reasoning_effort", out _), Is.False);
            Assert.That(error.ToString(), Does.Not.Contain("внешнему"));
            if (!redirect)
            {
                var yaml = await File.ReadAllTextAsync(Path.Combine(directory, "specification.yaml"));
                Assert.That(new SpecificationParser().Parse(yaml).IsSuccess, Is.True);
                Assert.That(requests[1].GetProperty("messages").GetArrayLength(), Is.EqualTo(4));
                Assert.That(requests[1].GetProperty("messages")[3].GetProperty("content").GetString(), Does.Contain("UNSUPPORTED_VERSION"));
            }
        }
        finally
        {
            foreach (var (key, value) in savedEnvironment) Environment.SetEnvironmentVariable(key, value);
            Directory.Delete(directory, recursive: true);
            await app.StopAsync(CancellationToken.None);
        }
    }
}
