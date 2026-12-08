using BookTracker.Core.Entities;
using BookTracker.Core.Interfaces;
using BookTracker.Core.Services;

namespace BookTracker.Tests;

public class ReviewServiceTests
{
    [Fact]
    public async Task GetForBookAsync_WithUnknownBook_ReturnsNull()
    {
        var service = new ReviewService(new InMemoryReviewRepository(), new InMemoryBookRepository());

        Assert.Null(await service.GetForBookAsync(999));
    }

    [Fact]
    public async Task GetForBookAsync_WithNoReviews_ReturnsEmptyList()
    {
        var books = new InMemoryBookRepository();
        books.Add(new Book { Id = 1, Title = "Dune" });
        var service = new ReviewService(new InMemoryReviewRepository(), books);

        var reviews = await service.GetForBookAsync(1);

        Assert.NotNull(reviews);
        Assert.Empty(reviews);
    }

    [Fact]
    public async Task GetForBookAsync_ReturnsOnlyThatBooksReviews_NewestFirst()
    {
        var seeded = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var books = new InMemoryBookRepository();
        books.Add(new Book { Id = 1, Title = "Dune" });
        var reviews = new InMemoryReviewRepository();
        reviews.Add(new Review { Id = 1, BookId = 1, ReviewerName = "Ada", Rating = 5, CreatedAt = seeded });
        reviews.Add(new Review { Id = 2, BookId = 1, ReviewerName = "Linus", Rating = 4, Comment = "Great", CreatedAt = seeded.AddDays(2) });
        reviews.Add(new Review { Id = 3, BookId = 2, ReviewerName = "Grace", Rating = 3, CreatedAt = seeded.AddDays(5) });
        var service = new ReviewService(reviews, books);

        var result = await service.GetForBookAsync(1);

        Assert.NotNull(result);
        Assert.Equal(["Linus", "Ada"], result!.Select(r => r.ReviewerName));
        Assert.Equal("Great", result[0].Comment);
        Assert.Equal(seeded.AddDays(2), result[0].CreatedAt);
    }

    private sealed class InMemoryReviewRepository : IReviewRepository
    {
        private readonly List<Review> _reviews = [];

        public void Add(Review review) => _reviews.Add(review);

        public Task<IReadOnlyList<Review>> GetByBookIdAsync(int bookId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Review>>(
                _reviews.Where(r => r.BookId == bookId)
                    .OrderByDescending(r => r.CreatedAt)
                    .ThenByDescending(r => r.Id)
                    .ToList());
    }

    private sealed class InMemoryBookRepository : IBookRepository
    {
        private readonly List<Book> _books = [];

        public void Add(Book book) => _books.Add(book);

        public Task<IReadOnlyList<Book>> GetAllAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Book>>(_books);

        public Task<Book?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(_books.FirstOrDefault(b => b.Id == id));

        public Task<IReadOnlyList<Book>> SearchByTitleAsync(string term, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Book>>(
                _books.Where(b => b.Title.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList());

        public Task AddAsync(Book book, CancellationToken ct = default)
        {
            _books.Add(book);
            return Task.CompletedTask;
        }

        public Task<bool> UpdateAsync(Book book, CancellationToken ct = default) => Task.FromResult(true);

        public Task<bool> DeleteAsync(int id, CancellationToken ct = default)
            => Task.FromResult(_books.RemoveAll(b => b.Id == id) > 0);
    }
}
