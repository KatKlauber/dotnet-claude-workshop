using BookTracker.Core.Entities;

namespace BookTracker.Core.Interfaces;

/// <summary>
/// Persistence port for authors. Implemented in the Data layer so Core stays free of EF Core.
/// </summary>
public interface IAuthorRepository
{
    /// <summary>Loads all authors, ordered by name.</summary>
    Task<IReadOnlyList<Author>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Loads one author, or <c>null</c> if it doesn't exist.</summary>
    Task<Author?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>Saves a new author; its generated id is set on <paramref name="author"/>.</summary>
    Task AddAsync(Author author, CancellationToken ct = default);

    /// <summary>Saves changes to an existing author.</summary>
    Task<bool> UpdateAsync(Author author, CancellationToken ct = default);

    /// <summary>Deletes an author. Returns <c>false</c> if no author has that id.</summary>
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);

    /// <summary>Returns <c>true</c> if any book references the author.</summary>
    Task<bool> HasBooksAsync(int authorId, CancellationToken ct = default);
}
