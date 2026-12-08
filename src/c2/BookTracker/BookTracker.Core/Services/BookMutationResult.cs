using BookTracker.Core.Dtos;

namespace BookTracker.Core.Services;

public enum BookMutationStatus
{
    Success,
    BookNotFound,
    AuthorNotFound,
}

/// <summary>
/// Outcome of a create/update on a book. Distinguishes a missing book from a missing author so the
/// API can return the right status code (404 vs. a validation problem).
/// </summary>
public readonly record struct BookMutationResult(BookMutationStatus Status, BookDto? Book)
{
    /// <summary>A successful create/update, carrying the resulting book.</summary>
    public static BookMutationResult Ok(BookDto book) => new(BookMutationStatus.Success, book);

    /// <summary>The book being updated doesn't exist.</summary>
    public static BookMutationResult BookNotFound() => new(BookMutationStatus.BookNotFound, null);

    /// <summary>The request referenced an author that doesn't exist.</summary>
    public static BookMutationResult AuthorNotFound() => new(BookMutationStatus.AuthorNotFound, null);
}
