using BookTracker.Core.Entities;

namespace BookTracker.Core.Interfaces;

/// <summary>
/// Persistence port for books. Implemented in the Data layer so Core stays free of EF Core.
/// </summary>
public interface IBookRepository
{
    /// <summary>Loads all books, with their authors, ordered by title.</summary>
    Task<IReadOnlyList<Book>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Loads one book, with its author, or <c>null</c> if it doesn't exist.</summary>
    Task<Book?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>Loads the books whose title contains <paramref name="term"/>, ordered by title.</summary>
    Task<IReadOnlyList<Book>> SearchByTitleAsync(string term, CancellationToken ct = default);

    /// <summary>Saves a new book; its generated id is set on <paramref name="book"/>.</summary>
    Task AddAsync(Book book, CancellationToken ct = default);

    /// <summary>Saves changes to an existing book.</summary>
    Task<bool> UpdateAsync(Book book, CancellationToken ct = default);

    /// <summary>Deletes a book. Returns <c>false</c> if no book has that id.</summary>
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
}
