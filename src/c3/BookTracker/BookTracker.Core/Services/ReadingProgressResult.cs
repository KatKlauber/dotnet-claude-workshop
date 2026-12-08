using BookTracker.Core.Dtos;

namespace BookTracker.Core.Services;

public enum ReadingProgressResultStatus
{
    Success,
    BookNotFound,
    Invalid,
}

/// <summary>
/// Outcome of a reading-progress update. Distinguishes a missing book (404) from a rule violation
/// (400). For <see cref="ReadingProgressResultStatus.Invalid"/>, <see cref="ErrorField"/> names the
/// offending request field (<c>status</c> or <c>currentPage</c>) and <see cref="Error"/> explains why.
/// </summary>
public readonly record struct ReadingProgressResult(
    ReadingProgressResultStatus Status,
    ReadingProgressDto? Progress,
    string? ErrorField,
    string? Error)
{
    public static ReadingProgressResult Ok(ReadingProgressDto progress)
        => new(ReadingProgressResultStatus.Success, progress, null, null);

    public static ReadingProgressResult BookNotFound()
        => new(ReadingProgressResultStatus.BookNotFound, null, null, null);

    public static ReadingProgressResult Invalid(string field, string error)
        => new(ReadingProgressResultStatus.Invalid, null, field, error);
}
