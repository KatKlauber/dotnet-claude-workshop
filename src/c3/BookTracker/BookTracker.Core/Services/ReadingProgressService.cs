using BookTracker.Core.Dtos;
using BookTracker.Core.Entities;
using BookTracker.Core.Interfaces;

namespace BookTracker.Core.Services;

/// <summary>
/// Reading-progress rules (spec R1–R6 in <c>specs/reading-progress.md</c>):
/// forward-only WantToRead → Reading → Completed, Completed is terminal,
/// 0 ≤ page ≤ Book.TotalPages, StartedOn stamped on entering Reading, and FinishedOn stamped plus
/// page pinned to TotalPages on entering Completed.
/// </summary>
public class ReadingProgressService : IReadingProgressService
{
    private const string StatusField = "status";
    private const string PageField = "currentPage";

    private readonly IBookRepository _books;
    private readonly IReadingProgressRepository _progress;
    private readonly TimeProvider _time;

    public ReadingProgressService(IBookRepository books, IReadingProgressRepository progress, TimeProvider time)
    {
        _books = books;
        _progress = progress;
        _time = time;
    }

    public async Task<ReadingProgressDto?> GetAsync(int bookId, CancellationToken ct = default)
    {
        var book = await _books.GetByIdAsync(bookId, ct);
        if (book is null)
        {
            return null;
        }

        var progress = await _progress.GetForBookAsync(bookId, ct);
        return progress is null
            ? new ReadingProgressDto(bookId, ReadingStatus.WantToRead, 0, book.TotalPages, null, null)
            : ToDto(progress, book.TotalPages);
    }

    public async Task<ReadingProgressResult> UpdateAsync(
        int bookId, UpdateReadingProgressRequest request, CancellationToken ct = default)
    {
        // R6: the book must exist (404), then every rule is checked before anything is changed.
        var book = await _books.GetByIdAsync(bookId, ct);
        if (book is null)
        {
            return ReadingProgressResult.BookNotFound();
        }

        var existing = await _progress.GetForBookAsync(bookId, ct);
        var from = existing?.Status ?? ReadingStatus.WantToRead;
        var to = request.Status;
        var totalPages = book.TotalPages;

        if (!Enum.IsDefined(to))
        {
            return ReadingProgressResult.Invalid(StatusField, $"Unknown status '{to}'.");
        }

        // R5: Completed is terminal, including a repeat of the same values.
        if (from == ReadingStatus.Completed)
        {
            return ReadingProgressResult.Invalid(StatusField, "This book is already completed; its progress can no longer change.");
        }

        // R1: forward only, and Completed can only be reached from Reading.
        if (to < from)
        {
            return ReadingProgressResult.Invalid(StatusField, $"Cannot move from {from} back to {to}.");
        }

        if (to == ReadingStatus.Completed && from != ReadingStatus.Reading)
        {
            return ReadingProgressResult.Invalid(StatusField, $"Cannot skip from {from} to Completed; start Reading first.");
        }

        // R2: inclusive bounds, checked before Completed pins the page.
        var page = request.CurrentPage ?? existing?.CurrentPage ?? 0;
        if (page < 0 || page > totalPages)
        {
            return ReadingProgressResult.Invalid(PageField, $"Page must be between 0 and {totalPages}; got {page}.");
        }

        // All rules passed, so apply the change.
        var today = DateOnly.FromDateTime(_time.GetUtcNow().UtcDateTime);
        var progress = existing ?? new ReadingProgress { BookId = bookId, Status = ReadingStatus.WantToRead };
        var entering = to != from;

        progress.CurrentPage = page;

        if (entering && to == ReadingStatus.Reading)
        {
            // R3: stamp on entry only. Reading → Reading keeps the original date.
            progress.StartedOn = today;
        }

        if (entering && to == ReadingStatus.Completed)
        {
            // R4: stamp FinishedOn and pin the page. StartedOn is kept.
            progress.FinishedOn = today;
            progress.CurrentPage = totalPages;
        }

        progress.Status = to;

        if (existing is null)
        {
            await _progress.AddAsync(progress, ct);
        }
        else
        {
            await _progress.UpdateAsync(progress, ct);
        }

        return ReadingProgressResult.Ok(ToDto(progress, totalPages));
    }

    private static ReadingProgressDto ToDto(ReadingProgress progress, int totalPages) => new(
        progress.BookId,
        progress.Status,
        progress.CurrentPage,
        totalPages,
        progress.StartedOn,
        progress.FinishedOn);
}
