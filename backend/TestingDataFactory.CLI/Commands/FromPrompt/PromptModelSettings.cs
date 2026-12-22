using System.Globalization;
using System.Net;
using TestingDataFactory.CLI.Configuration;
using TestingDataFactory.CLI.Infrastructure;
using TestingDataFactory.SpecificationGeneration.Configuration;

namespace TestingDataFactory.CLI.Commands.FromPrompt;

internal sealed class PromptModelSettings(ModelClientOptions options, bool local, bool warnOnRemote)
{
    public ModelClientOptions Options { get; } = options;
    public bool Local { get; } = local;
    public bool WarnOnRemote { get; } = warnOnRemote;
}

internal sealed class PromptModelSettingsResolver(CliConfiguration configuration)
{
    private const string DefaultLocalEndpoint = "http://127.0.0.1:11434/v1";
    private const string LocalPlaceholderKey = "local";
    public PromptModelSettings Resolve(string? requestedProvider)
    {
        var config = configuration.Values;
        var provider = requestedProvider ?? config["ai:defaultProvider"] ?? "remote";
        if (provider is not ("remote" or "local")) throw new CliInputException("--ai", "Укажите remote или local.");
        var local = provider == "local";
        var prefix = "ai:" + provider + ":";
        var options = new ModelClientOptions();
        var address = config[prefix + "baseUrl"] ?? (local ? DefaultLocalEndpoint : options.BaseUrl);
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            (!local && uri.Scheme != "https") || (local && !IsLoopback(uri)) ||
            uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0)
            throw new CliInputException(prefix + "baseUrl", local
                ? "Локальная модель требует HTTP/HTTPS-адрес loopback без ключей в URL."
                : "Удалённая модель требует HTTPS-адрес без ключей в URL.");
        options.BaseUrl = address;
        options.Model = config[prefix + "model"] ?? (local ? "" : options.Model);
        options.ApiKey = config[prefix + "apiKey"] ?? (local ? LocalPlaceholderKey : "");
        if (local && string.IsNullOrWhiteSpace(options.ApiKey)) options.ApiKey = LocalPlaceholderKey;
        options.UseReasoningEffort = !local;
        if (string.IsNullOrWhiteSpace(options.Model)) throw new CliInputException(prefix + "model", "Задайте имя модели в настройках или окружении.");
        if (string.IsNullOrWhiteSpace(options.ApiKey)) throw new CliInputException(prefix + "apiKey", "Задайте ключ модели в настройках или окружении.");
        if (config["ai:maxCorrectionAttempts"] is { } corrections)
        {
            if (!int.TryParse(corrections, NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count > ModelClientOptions.MaxAllowedCorrectionAttempts)
                throw new CliInputException("ai:maxCorrectionAttempts", $"Допустимо от 0 до {ModelClientOptions.MaxAllowedCorrectionAttempts} исправлений.");
            options.MaxCorrectionAttempts = count;
        }
        if (config[prefix + "requestTimeout"] is { } timeout)
        {
            if (!TimeSpan.TryParse(timeout, CultureInfo.InvariantCulture, out var duration) || duration <= TimeSpan.Zero || duration > ModelClientOptions.MaxAllowedRequestTimeout)
                throw new CliInputException(prefix + "requestTimeout", $"Укажите интервал больше нуля и не более {ModelClientOptions.MaxAllowedRequestTimeout:c}.");
            options.RequestTimeout = duration;
        }
        var warning = true;
        if (!local && config["ai:warnOnRemote"] is { } warn && !bool.TryParse(warn, out warning))
            throw new CliInputException("ai:warnOnRemote", "Допустимо true или false.");
        return new(options, local, warning);
    }

    private static bool IsLoopback(Uri uri) => uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        (IPAddress.TryParse(uri.IdnHost.Trim('[', ']'), out var address) && IPAddress.IsLoopback(address));
}
