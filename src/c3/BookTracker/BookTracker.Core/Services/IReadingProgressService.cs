using BookTracker.Core.Dtos;

namespace BookTracker.Core.Services;

public interface IReadingProgressService
{
    /// <summary>
    /// The book's progress, or the default (WantToRead, page 0, no dates) if none is saved yet.
    /// Returns null only if the book does not exist. Never writes.
    /// </summary>
    Task<ReadingProgressDto?> GetAsync(int bookId, CancellationToken ct = default);

    /// <summary>
    /// Creates or updates the book's progress, enforcing the forward-only status rules and page bounds.
    /// Nothing is written unless every rule passes.
    /// </summary>
    Task<ReadingProgressResult> UpdateAsync(int bookId, UpdateReadingProgressRequest request, CancellationToken ct = default);
}
