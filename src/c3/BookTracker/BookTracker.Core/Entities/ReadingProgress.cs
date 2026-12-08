using BookTracker.Core.Dtos;

namespace BookTracker.Core.Entities;

/// <summary>
/// How far through a book the reader is. Exactly one record per book (unique <see cref="BookId"/>).
/// Total pages are deliberately not stored here; they always come from <see cref="Book.TotalPages"/>.
/// </summary>
public class ReadingProgress
{
    public int Id { get; set; }

    public int BookId { get; set; }

    public Book? Book { get; set; }

    public ReadingStatus Status { get; set; } = ReadingStatus.WantToRead;

    public int CurrentPage { get; set; }

    public DateOnly? StartedOn { get; set; }

    public DateOnly? FinishedOn { get; set; }
}
