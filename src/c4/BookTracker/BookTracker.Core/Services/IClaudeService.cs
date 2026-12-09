using BookTracker.Core.Dtos;

namespace BookTracker.Core.Services;

public interface IClaudeService
{
    /// <summary>One chat turn. The returned <see cref="ChatResponse.SessionId"/> is left empty for the caller to fill in.</summary>
    Task<ChatResponse> ChatAsync(string userMessage, IReadOnlyList<ChatTurn> history, CancellationToken ct);
}
