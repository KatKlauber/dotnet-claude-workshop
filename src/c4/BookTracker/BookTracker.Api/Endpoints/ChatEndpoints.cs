using System.Text.Json;
using System.Text.RegularExpressions;
using Anthropic.Exceptions;
using BookTracker.Core.Dtos;
using BookTracker.Core.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Caching.Distributed;

namespace BookTracker.Api.Endpoints;

public static partial class ChatEndpoints
{
    /// <summary>Rate-limit policy name; registered in Program.cs.</summary>
    public const string RateLimitPolicy = "chat";

    private const string HistoryKeyPrefix = "chat:history:";
    private const int MaxMessageLength = 4_000;
    private const int MaxSessionIdLength = 64;

    // Only the most recent turns are kept, so each request's cost stays bounded.
    private const int MaxStoredTurns = 20;

    private static readonly DistributedCacheEntryOptions HistoryExpiry =
        new() { SlidingExpiration = TimeSpan.FromMinutes(30) };

    [GeneratedRegex("^[A-Za-z0-9-]+$")]
    private static partial Regex SessionIdPattern();

    public static IEndpointRouteBuilder MapChatEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/chat").WithTags("Chat").RequireRateLimiting(RateLimitPolicy);

        group.MapPost("/", async Task<Results<Ok<ChatResponse>, ValidationProblem, ProblemHttpResult>> (
            ChatRequest request, IClaudeService claude, IDistributedCache cache, ILoggerFactory loggers,
            CancellationToken ct) =>
        {
            var errors = Validate(request);
            if (errors.Count > 0)
            {
                return TypedResults.ValidationProblem(errors);
            }

            // A new conversation gets a random, unguessable id from the server.
            var sessionId = string.IsNullOrEmpty(request.SessionId) ? Guid.NewGuid().ToString("N") : request.SessionId;
            var key = HistoryKeyPrefix + sessionId;

            // History survives across stateless HTTP requests via the distributed cache (keyed by SessionId).
            var stored = await cache.GetStringAsync(key, ct);
            var history = stored is null
                ? new List<ChatTurn>()
                : JsonSerializer.Deserialize<List<ChatTurn>>(stored) ?? [];

            ChatResponse response;
            try
            {
                response = await claude.ChatAsync(request.Message, history, ct);
            }
            catch (Exception ex) when (ToProblem(ex) is { } problem)
            {
                loggers.CreateLogger(typeof(ChatEndpoints)).LogError(ex, "Chat request failed.");
                return problem;
            }

            history.Add(new ChatTurn("user", request.Message));
            history.Add(new ChatTurn("assistant", response.Reply));
            if (history.Count > MaxStoredTurns)
            {
                history.RemoveRange(0, history.Count - MaxStoredTurns);
            }
            await cache.SetStringAsync(key, JsonSerializer.Serialize(history), HistoryExpiry, ct);

            return TypedResults.Ok(response with { SessionId = sessionId });
        });

        return app;
    }

    private static Dictionary<string, string[]> Validate(ChatRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Message))
        {
            errors["message"] = ["Message is required."];
        }
        else if (request.Message.Length > MaxMessageLength)
        {
            errors["message"] = [$"Message must be at most {MaxMessageLength} characters."];
        }

        if (!string.IsNullOrEmpty(request.SessionId)
            && (request.SessionId.Length > MaxSessionIdLength || !SessionIdPattern().IsMatch(request.SessionId)))
        {
            errors["sessionId"] = [$"SessionId must be at most {MaxSessionIdLength} letters, digits or '-'."];
        }

        return errors;
    }

    /// <summary>Maps a failure calling Claude to a response; null lets anything else go to the global handler.</summary>
    private static ProblemHttpResult? ToProblem(Exception ex) => ex switch
    {
        AnthropicRateLimitException or Anthropic5xxException or AnthropicIOException => TypedResults.Problem(
            "Claude is busy right now. Try again shortly.", statusCode: StatusCodes.Status503ServiceUnavailable),
        AnthropicUnauthorizedException or AnthropicForbiddenException => TypedResults.Problem(
            "Chat is misconfigured.", statusCode: StatusCodes.Status502BadGateway),
        AnthropicException or InvalidOperationException => TypedResults.Problem(
            "Chat couldn't complete this request.", statusCode: StatusCodes.Status502BadGateway),
        _ => null,
    };
}
