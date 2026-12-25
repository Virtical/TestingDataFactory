using System.Net;
using System.Net.Http.Json;
using MassTransit;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using TestingDataFactory.Contracts;
using TestingDataFactory.Worker.Configuration;
using TestingDataFactory.Worker.Enums;
using TestingDataFactory.Worker.Messaging;

namespace TestingDataFactory.Worker.Tests;

[TestFixture]
public sealed class EnumSuggestionTests
{
    [TestCase(false)]
    [TestCase(true, Explicit = true, TestName = "EnumSuggestionsLocalRabbitMq")]
    public async Task RequestResponse_UsesNamedQueueAndPreservesCommas(bool rabbit)
    {
        var queue = rabbit ? $"enum-test-{Guid.NewGuid():N}" : MessagingTopology.SuggestEnumQueue;
        var services = new ServiceCollection();
        services.AddSingleton(new TavilySearch(null));
        services.AddOptions<ModelClientOptions>();
        services.AddSingleton<IChatClient>(new FakeChat("""[" Alpha ", "Alpha", " ", "Beta, Inc.", "Gamma"]"""));
        services.AddScoped<EnumSuggestionService>();
        services.AddMassTransit(config =>
        {
            config.AddConsumer<SuggestEnumConsumer>().Endpoint(e =>
            {
                e.Name = queue;
                e.Temporary = rabbit;
            });
            if (rabbit)
            {
                var settings = new ConfigurationBuilder().AddJsonFile("appsettings.Development.json").Build()
                    .GetSection("RabbitMQ").Get<RabbitMqOptions>()!;
                config.UsingRabbitMq((context, bus) =>
                {
                    bus.Host(new Uri(settings.HostAddress), host =>
                    {
                        host.Username(settings.Username);
                        host.Password(settings.Password);
                    });
                    bus.ConfigureEndpoints(context);
                });
            }
            else config.UsingInMemory((context, bus) => bus.ConfigureEndpoints(context));
        });
        await using var provider = services.BuildServiceProvider();
        var bus = provider.GetRequiredService<IBusControl>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await bus.StartAsync(timeout.Token);
        try
        {
            // The test queue is exclusive. Send to its exchange without redeclaring the queue.
            var address = rabbit ? $"exchange:{queue}?durable=false&autodelete=true" : $"queue:{queue}";
            var client = bus.CreateRequestClient<SuggestEnum>(new Uri(address), RequestTimeout.After(s: 5));
            var response = await client.GetResponse<EnumSuggestions>(new SuggestEnum("Brands", "generate", 2), timeout.Token);
            Assert.That(response.Message.Items, Is.EqualTo(new EnumSuggestion[]
            {
                new("Alpha", null), new("Beta, Inc.", null)
            }));
        }
        finally
        {
            await bus.StopAsync();
        }
    }

    [Test]
    public async Task Web_UsesOnlyValuesFromSearchAndLinksFromProvider()
    {
        using var search = new TavilySearch("test", new FakeSearch());
        var chat = new FakeChat("```json\n[\"Alpha\", \"Invented\", \"Unsafe\", \"Beta\"]\n```");
        var result = await Service(search, chat).SuggestAsync(new("Brands", "web", 10), default);
        Assert.That(result.Error, Is.Null);
        Assert.That(result.Items, Is.EqualTo(new EnumSuggestion[]
        {
            new("Alpha", "https://example.test/a"), new("Beta", "https://example.test/b")
        }));
        Assert.That(chat.UserMessage, Does.Contain("Alpha").And.Not.Contain("Unsafe"));
    }

    [Test]
    public async Task Web_MissingKey_DoesNotSubstituteGeneratedValues()
    {
        using var search = new TavilySearch(null);
        var chat = new FakeChat("[]");
        var result = await Service(search, chat).SuggestAsync(new("Brands", "web", 5), default);
        Assert.That(result.Error, Does.Contain("Tavily"));
        Assert.That(chat.UserMessage, Is.Null);
    }

    [TestCase("web", 0)]
    [TestCase("generate", 101)]
    [TestCase("other", 1)]
    public void InvalidRequestsAreRejected(string mode, int limit)
    {
        Assert.That(new SuggestEnum("Brands", mode, limit).IsValid(), Is.False);
    }

    [Test]
    public async Task ModelFailure_DoesNotLeakResponse()
    {
        using var search = new TavilySearch(null);
        var result = await Service(search, new FakeChat("provider detail")).SuggestAsync(
            new("Brands", "generate", 10), default);
        Assert.That(result.Error, Is.Not.Null.And.Not.Contains("provider detail"));
        Assert.That(result.Items, Is.Empty);
    }

    private static EnumSuggestionService Service(TavilySearch search, IChatClient chat) =>
        new(search, Options.Create(new ModelClientOptions()), chat);

    private sealed class FakeSearch : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.That(request.RequestUri!.AbsoluteUri, Is.EqualTo("https://api.tavily.com/search"));
            Assert.That(request.Headers.Authorization?.ToString(), Is.EqualTo("Bearer test"));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    results = new SearchExcerpt[]
                    {
                        new("https://example.test/a", "Brand Alpha"),
                        new("javascript:alert(0)", "Unsafe"),
                        new("https://example.test/b", "Brand Beta")
                    }
                })
            });
        }
    }

    private sealed class FakeChat(string text) : IChatClient
    {
        public string? UserMessage { get; private set; }

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            UserMessage = messages.Last().Text;
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, text)));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;
        public void Dispose() { }
    }
}
