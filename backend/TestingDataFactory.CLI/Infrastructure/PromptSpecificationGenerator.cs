using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;
using TestingDataFactory.CLI.Commands.FromPrompt;
using TestingDataFactory.SpecificationGeneration;
using TestingDataFactory.SpecificationGeneration.Extraction;
using TestingDataFactory.SpecificationGeneration.Model;
using TestingDataFactory.SpecificationGeneration.Validation;

namespace TestingDataFactory.CLI.Infrastructure;

internal sealed class PromptSpecificationGenerator(ISpecificationResponseExtractor extractor, ISpecificationValidator validator)
    : IPromptSpecificationGenerator
{
    public async Task<SpecificationGenerationResult> GenerateAsync(string prompt, PromptModelSettings settings, CancellationToken token)
    {
        using var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = !settings.Local };
        if (settings.Local)
            handler.ConnectCallback = async (context, cancellationToken) =>
            {
                var address = context.DnsEndPoint.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                    ? IPAddress.Loopback : IPAddress.Parse(context.DnsEndPoint.Host);
                if (!IPAddress.IsLoopback(address)) throw new HttpRequestException("Ожидается loopback.");
                var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), cancellationToken);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch { socket.Dispose(); throw; }
            };
        using var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        var options = Options.Create(settings.Options);
        using var chat = new ChatClient(settings.Options.Model, new ApiKeyCredential(settings.Options.ApiKey), new OpenAIClientOptions
        {
            Endpoint = new Uri(settings.Options.BaseUrl), RetryPolicy = new ClientRetryPolicy(0),
            Transport = new HttpClientPipelineTransport(http)
        }).AsIChatClient();
        var client = new OpenAiCompatibleSpecificationModelClient(chat, options);
        return await new SpecificationGenerationService(client, extractor, validator, options).GenerateAsync(prompt, token);
    }
}
