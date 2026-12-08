using BookTracker.Core.Dtos;

namespace BookTracker.Core.Services;

public interface IReviewService
{
    /// <summary>
    /// Reviews for a book, newest first. Returns <c>null</c> when the book does not exist, so the API can
    /// tell "no such book" (404) apart from "book with no reviews" (empty list).
    /// </summary>
    Task<IReadOnlyList<ReviewDto>?> GetForBookAsync(int bookId, CancellationToken ct = default);
}
