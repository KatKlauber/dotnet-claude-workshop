using System.ComponentModel.DataAnnotations;

namespace BookTracker.Core.Dtos;

/// <summary>Read model for an author returned across the API boundary.</summary>
public record AuthorDto(int Id, string Name);

public record CreateAuthorRequest([Required, StringLength(300, MinimumLength = 1)] string Name);

public record UpdateAuthorRequest([Required, StringLength(300, MinimumLength = 1)] string Name);
