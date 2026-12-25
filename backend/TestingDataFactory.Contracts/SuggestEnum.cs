namespace TestingDataFactory.Contracts;

public sealed record SuggestEnum(string Prompt, string Mode, int Limit)
{
    public const int MaxPromptLength = 400;
    public const int MaxLimit = 100;

    public bool IsValid() => Mode is "web" or "generate" && Limit is >= 1 and <= MaxLimit &&
        !string.IsNullOrWhiteSpace(Prompt) && Prompt.Length <= MaxPromptLength && !Prompt.Contains('\0');
}

public sealed record EnumSuggestion(string Value, string? SourceUrl);

public sealed record EnumSuggestions(EnumSuggestion[] Items, string? Error = null);
