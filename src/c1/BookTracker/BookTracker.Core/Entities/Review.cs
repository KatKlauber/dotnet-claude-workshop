namespace BookTracker.Core.Entities;

/// <summary>
/// A reader's review of a book. One book can have many reviews (one-to-many).
/// </summary>
public class Review
{
    public int Id { get; set; }

    public int BookId { get; set; }

    public Book? Book { get; set; }

    public string ReviewerName { get; set; } = string.Empty;

    /// <summary>Star rating, 1–5.</summary>
    public int Rating { get; set; }

    public string? Comment { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
