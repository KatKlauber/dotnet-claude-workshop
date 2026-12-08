namespace BookTracker.Core.Dtos;

/// <summary>Read model returned across the API boundary. Endpoints never return EF entities.</summary>
public record ReviewDto(
    int Id,
    int BookId,
    string ReviewerName,
    int Rating,
    string? Comment,
    DateTimeOffset CreatedAt);
