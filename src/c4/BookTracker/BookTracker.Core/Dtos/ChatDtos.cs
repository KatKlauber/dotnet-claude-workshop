namespace BookTracker.Core.Dtos;

public record ChatTurn(string Role, string Content);              // "user" / "assistant"

/// <summary>Omit <see cref="SessionId"/> to start a new conversation; the response returns the id to reuse.</summary>
public record ChatRequest(string? SessionId, string Message);

public record ChatResponse(
    string SessionId, string Reply, int InputTokens, int OutputTokens, int CacheReadInputTokens);
