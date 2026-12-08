using System.Text.Json.Serialization;

namespace BookTracker.Core.Dtos;

/// <summary>
/// Where a reader is with a book. The numeric order is the only allowed direction of travel:
/// status moves forward and never back. Serialized as a string on the wire and stored as a string.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReadingStatus>))]
public enum ReadingStatus
{
    WantToRead = 0,
    Reading = 1,
    Completed = 2,
}

/// <summary>
/// Read model returned across the API boundary. <see cref="TotalPages"/> comes from the book and
/// is never stored on the progress record.
/// </summary>
public record ReadingProgressDto(
    int BookId,
    ReadingStatus Status,
    int CurrentPage,
    int TotalPages,
    DateOnly? StartedOn,
    DateOnly? FinishedOn);

/// <summary>A progress update. If <see cref="CurrentPage"/> is omitted, the stored page is kept.</summary>
public record UpdateReadingProgressRequest(
    ReadingStatus Status,
    int? CurrentPage);
