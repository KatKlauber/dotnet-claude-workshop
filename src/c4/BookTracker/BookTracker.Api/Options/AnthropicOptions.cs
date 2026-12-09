namespace BookTracker.Api.Options;

public class AnthropicOptions
{
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "claude-opus-5-5";
    public int MaxTokens { get; set; } = 16000;
    public string SystemPrompt { get; set; } = "";
}