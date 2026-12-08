using BookTracker.Core.Dtos;
using BookTracker.Core.Entities;
using BookTracker.Core.Interfaces;

namespace BookTracker.Core.Services;

public class ReviewService : IReviewService
{
    private readonly IReviewRepository _reviews;
    private readonly IBookRepository _books;

    public ReviewService(IReviewRepository reviews, IBookRepository books)
    {
        _reviews = reviews;
        _books = books;
    }

    public async Task<IReadOnlyList<ReviewDto>?> GetForBookAsync(int bookId, CancellationToken ct = default)
    {
        if (await _books.GetByIdAsync(bookId, ct) is null)
        {
            return null;
        }

        var reviews = await _reviews.GetByBookIdAsync(bookId, ct);
        return reviews.Select(ToDto).ToList();
    }

    private static ReviewDto ToDto(Review review) => new(
        review.Id,
        review.BookId,
        review.ReviewerName,
        review.Rating,
        review.Comment,
        review.CreatedAt);
}
