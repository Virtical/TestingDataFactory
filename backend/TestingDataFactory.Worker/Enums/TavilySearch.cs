using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace TestingDataFactory.Worker.Enums;

internal sealed record SearchExcerpt(string Url, string Content);

internal sealed class TavilySearch(string? apiKey, HttpMessageHandler? handler = null) : IDisposable
{
    private readonly HttpClient client = new(handler ?? new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(20),
        MaxResponseContentBufferSize = 2_000_000
    };

    public bool Configured => !string.IsNullOrWhiteSpace(apiKey);

    public async Task<SearchExcerpt[]> SearchAsync(string prompt, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.tavily.com/search")
        {
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", apiKey) },
            Content = JsonContent.Create(new { query = prompt, search_depth = "advanced", max_results = 8, chunks_per_source = 3 })
        };
        using var response = await client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SearchResponse>(token);
        return (result?.Results ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item?.Content) &&
                Uri.TryCreate(item.Url, UriKind.Absolute, out var url) &&
                url.Scheme is "http" or "https" && url.UserInfo.Length == 0 && item.Url.Length <= 2048)
            .Take(8)
            .Select(item => item with { Content = item.Content[..Math.Min(item.Content.Length, 4000)] })
            .ToArray();
    }

    private sealed record SearchResponse(SearchExcerpt[] Results);

    public void Dispose() => client.Dispose();
}
