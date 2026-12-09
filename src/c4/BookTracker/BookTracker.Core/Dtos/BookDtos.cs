using System.ComponentModel.DataAnnotations;

namespace BookTracker.Core.Dtos;

/// <summary>Read model returned across the API boundary. Endpoints never return EF entities.</summary>
public record BookDto(
    int Id,
    string Title,
    AuthorDto Author,
    string? Isbn,
    int TotalPages,
    string? Genre,
    DateTimeOffset CreatedAt);

// Limits match BookTrackerDbContext.OnModelCreating; enforced by AddValidation() in the API.
public record CreateBookRequest(
    [Required, StringLength(500, MinimumLength = 1)] string Title,
    [Range(1, int.MaxValue)] int AuthorId,
    [StringLength(20)] string? Isbn,
    [Range(1, 100_000)] int TotalPages,
    [StringLength(100)] string? Genre);

public record UpdateBookRequest(
    [Required, StringLength(500, MinimumLength = 1)] string Title,
    [Range(1, int.MaxValue)] int AuthorId,
    [StringLength(20)] string? Isbn,
    [Range(1, 100_000)] int TotalPages,
    [StringLength(100)] string? Genre);
