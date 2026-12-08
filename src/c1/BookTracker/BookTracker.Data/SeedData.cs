using BookTracker.Core.Entities;

namespace BookTracker.Data;

internal static class SeedData
{
    // Fixed timestamps keep migrations deterministic.
    private static readonly DateTimeOffset Seeded = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static readonly Author[] Authors =
    [
        new() { Id = 1, Name = "Andrew Hunt, David Thomas" },
        new() { Id = 2, Name = "Robert C. Martin" },
        new() { Id = 3, Name = "Eric Evans" },
        new() { Id = 4, Name = "Frank Herbert" },
        new() { Id = 5, Name = "Patrick Rothfuss" },
    ];

    public static readonly Book[] Books =
    [
        new() { Id = 1, Title = "The Pragmatic Programmer", AuthorId = 1, Isbn = "9780201616224", TotalPages = 352, Genre = "Software", CreatedAt = Seeded },
        new() { Id = 2, Title = "Clean Code", AuthorId = 2, Isbn = "9780132350884", TotalPages = 464, Genre = "Software", CreatedAt = Seeded },
        new() { Id = 3, Title = "Domain-Driven Design", AuthorId = 3, Isbn = "9780321125217", TotalPages = 560, Genre = "Software", CreatedAt = Seeded },
        new() { Id = 4, Title = "Dune", AuthorId = 4, Isbn = "9780441013593", TotalPages = 412, Genre = "Science Fiction", CreatedAt = Seeded },
        new() { Id = 5, Title = "The Name of the Wind", AuthorId = 5, Isbn = "9780756404741", TotalPages = 662, Genre = "Fantasy", CreatedAt = Seeded },
    ];

    public static readonly Review[] Reviews =
    [
        new() { Id = 1, BookId = 1, ReviewerName = "Ada", Rating = 5, Comment = "Still the best career advice for developers.", CreatedAt = Seeded.AddDays(3) },
        new() { Id = 2, BookId = 1, ReviewerName = "Linus", Rating = 4, Comment = "A few chapters feel dated, the rest is gold.", CreatedAt = Seeded.AddDays(10) },
        new() { Id = 3, BookId = 4, ReviewerName = "Grace", Rating = 5, Comment = "The spice must flow.", CreatedAt = Seeded.AddDays(1) },
        new() { Id = 4, BookId = 4, ReviewerName = "Alan", Rating = 4, Comment = null, CreatedAt = Seeded.AddDays(7) },
    ];
}
