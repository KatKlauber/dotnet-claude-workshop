using BookTracker.Core.Dtos;

namespace BookTracker.Core.Services;

public enum AuthorDeleteStatus
{
    Deleted,
    NotFound,
    HasBooks,
}

public interface IAuthorService
{
    /// <summary>Returns every author.</summary>
    Task<IReadOnlyList<AuthorDto>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Returns the author with the given id, or <c>null</c> if it doesn't exist.</summary>
    Task<AuthorDto?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>Creates an author and returns it with its new id.</summary>
    Task<AuthorDto> CreateAsync(CreateAuthorRequest request, CancellationToken ct = default);

    /// <summary>Renames an author. Returns <c>null</c> if no author has that id.</summary>
    Task<AuthorDto?> UpdateAsync(int id, UpdateAuthorRequest request, CancellationToken ct = default);

    /// <summary>
    /// Deletes an author. Refuses with <see cref="AuthorDeleteStatus.HasBooks"/> while any book still
    /// references them.
    /// </summary>
    Task<AuthorDeleteStatus> DeleteAsync(int id, CancellationToken ct = default);
}
