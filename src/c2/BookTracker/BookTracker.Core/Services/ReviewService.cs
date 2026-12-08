using BookTracker.Core.Dtos;
using BookTracker.Core.Entities;
using BookTracker.Core.Interfaces;

namespace BookTracker.Core.Services;

public class ReviewService : IReviewService
{
    private readonly IReviewRepository _reviews;

    /// <summary>Creates the service over the review repository.</summary>
    public ReviewService(IReviewRepository reviews)
    {
        _reviews = reviews;
    }

    /// <summary>Loads a book's reviews (newest first) and maps each one to a <see cref="ReviewDto"/>.</summary>
    public async Task<IReadOnlyList<ReviewDto>> GetForBookAsync(int bookId, CancellationToken ct = default)
    {
        var reviews = await _reviews.GetForBookAsync(bookId, ct);
        return reviews.Select(ToDto).ToList();
    }

    /// <summary>Maps a review entity to its API DTO.</summary>
    private static ReviewDto ToDto(Review review) => new(
        review.Id,
        review.BookId,
        review.Reviewer,
        review.Rating,
        review.Body,
        review.CreatedOn);
}
