using BookTracker.Core.Dtos;

namespace BookTracker.Core.Services;

public interface IBookService
{
    /// <summary>Returns every book in the catalog, with its author.</summary>
    Task<IReadOnlyList<BookDto>> GetAllAsync(CancellationToken ct = default);

    /// <summary>Returns the book with the given id, or <c>null</c> if it doesn't exist.</summary>
    Task<BookDto?> GetByIdAsync(int id, CancellationToken ct = default);

    /// <summary>Returns the books whose title contains <paramref name="term"/>.</summary>
    Task<IReadOnlyList<BookDto>> SearchAsync(string term, CancellationToken ct = default);

    /// <summary>
    /// Creates a book. Fails with <see cref="BookMutationStatus.AuthorNotFound"/> if the author doesn't exist.
    /// </summary>
    Task<BookMutationResult> CreateAsync(CreateBookRequest request, CancellationToken ct = default);

    /// <summary>
    /// Replaces a book's details. Fails with <see cref="BookMutationStatus.BookNotFound"/> or
    /// <see cref="BookMutationStatus.AuthorNotFound"/> when either is missing.
    /// </summary>
    Task<BookMutationResult> UpdateAsync(int id, UpdateBookRequest request, CancellationToken ct = default);

    /// <summary>Deletes a book. Returns <c>false</c> if no book has that id.</summary>
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
}
