using BookTracker.Core.Dtos;
using BookTracker.Core.Entities;
using BookTracker.Core.Interfaces;
using BookTracker.Core.Services;

namespace BookTracker.Tests;

/// <summary>Covers spec §5 (specs/reading-progress.md). Numbers in comments match the spec's test list.</summary>
public class ReadingProgressServiceTests
{
    private const int BookId = 1;
    private const int TotalPages = 300;
    private static readonly DateOnly Today = new(2026, 12, 8);
    private static readonly DateOnly Earlier = new(2026, 11, 1);

    private readonly InMemoryBookRepository _books = new();
    private readonly InMemoryReadingProgressRepository _progress = new();
    private readonly ReadingProgressService _service;

    public ReadingProgressServiceTests()
    {
        _books.Add(new Book { Id = BookId, Title = "Test Book", TotalPages = TotalPages });
        _service = new ReadingProgressService(_books, _progress, new FixedTimeProvider(Today));
    }

    private Task<ReadingProgressResult> Put(ReadingStatus status, int? page = null, int bookId = BookId)
        => _service.UpdateAsync(bookId, new UpdateReadingProgressRequest(status, page));

    private void Seed(ReadingStatus status, int page, DateOnly? started = null, DateOnly? finished = null)
        => _progress.Seed(new ReadingProgress
        {
            Id = 1, BookId = BookId, Status = status, CurrentPage = page, StartedOn = started, FinishedOn = finished,
        });

    private static void AssertInvalid(ReadingProgressResult result, string field)
    {
        Assert.Equal(ReadingProgressResultStatus.Invalid, result.Status);
        Assert.Equal(field, result.ErrorField);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
        Assert.Null(result.Progress);
    }

    // ---- Page bounds (R2) ----

    [Fact] // 1
    public async Task Page_Zero_IsAccepted()
    {
        var result = await Put(ReadingStatus.Reading, 0);

        Assert.Equal(ReadingProgressResultStatus.Success, result.Status);
        Assert.Equal(0, result.Progress!.CurrentPage);
    }

    [Fact] // 2
    public async Task Page_EqualToTotalPages_IsAccepted()
    {
        var result = await Put(ReadingStatus.Reading, TotalPages);

        Assert.Equal(ReadingProgressResultStatus.Success, result.Status);
        Assert.Equal(TotalPages, result.Progress!.CurrentPage);
    }

    [Fact] // 3
    public async Task Page_Negative_IsRejected()
        => AssertInvalid(await Put(ReadingStatus.Reading, -1), "currentPage");

    [Fact] // 4
    public async Task Page_AboveTotalPages_IsRejected()
        => AssertInvalid(await Put(ReadingStatus.Reading, TotalPages + 1), "currentPage");

    [Fact] // 5
    public async Task Page_Omitted_KeepsStoredPage()
    {
        Seed(ReadingStatus.Reading, 42, started: Earlier);

        var result = await Put(ReadingStatus.Reading, page: null);

        Assert.Equal(ReadingProgressResultStatus.Success, result.Status);
        Assert.Equal(42, result.Progress!.CurrentPage);
    }

    // ---- Transitions (R1, R5) ----

    [Fact] // 6
    public async Task NoRecord_ToWantToRead_CreatesRecordAtPageZeroWithNoDates()
    {
        var result = await Put(ReadingStatus.WantToRead);

        Assert.Equal(ReadingProgressResultStatus.Success, result.Status);
        var saved = Assert.Single(_progress.Rows);
        Assert.Equal(ReadingStatus.WantToRead, saved.Status);
        Assert.Equal(0, saved.CurrentPage);
        Assert.Null(saved.StartedOn);
        Assert.Null(saved.FinishedOn);
    }

    [Fact] // 7
    public async Task NoRecord_ToReading_IsAllowedAndCreatesRecord()
    {
        var result = await Put(ReadingStatus.Reading, 10);

        Assert.Equal(ReadingProgressResultStatus.Success, result.Status);
        Assert.Equal(ReadingStatus.Reading, Assert.Single(_progress.Rows).Status);
    }

    [Fact] // 8
    public async Task WantToRead_ToReading_IsAllowed()
    {
        Seed(ReadingStatus.WantToRead, 0);

        var result = await Put(ReadingStatus.Reading, 5);

        Assert.Equal(ReadingProgressResultStatus.Success, result.Status);
        Assert.Equal(ReadingStatus.Reading, result.Progress!.Status);
    }

    [Fact] // 9
    public async Task Reading_ToCompleted_IsAllowed()
    {
        Seed(ReadingStatus.Reading, 100, started: Earlier);

        var result = await Put(ReadingStatus.Completed);

        Assert.Equal(ReadingProgressResultStatus.Success, result.Status);
        Assert.Equal(ReadingStatus.Completed, result.Progress!.Status);
    }

    [Fact] // 10
    public async Task Reading_ToReading_UpdatesPageAndKeepsStartedOn()
    {
        Seed(ReadingStatus.Reading, 10, started: Earlier);

        var result = await Put(ReadingStatus.Reading, 50);

        Assert.Equal(ReadingProgressResultStatus.Success, result.Status);
        Assert.Equal(50, result.Progress!.CurrentPage);
        Assert.Equal(Earlier, result.Progress.StartedOn);
    }

    [Fact] // 11
    public async Task WantToRead_ToCompleted_IsRejected()
    {
        Seed(ReadingStatus.WantToRead, 0);

        AssertInvalid(await Put(ReadingStatus.Completed), "status");
    }

    [Fact] // 12
    public async Task NoRecord_ToCompleted_IsRejected()
    {
        AssertInvalid(await Put(ReadingStatus.Completed), "status");
        Assert.Empty(_progress.Rows);
    }

    [Fact] // 13
    public async Task Reading_ToWantToRead_IsRejected()
    {
        Seed(ReadingStatus.Reading, 10, started: Earlier);

        AssertInvalid(await Put(ReadingStatus.WantToRead), "status");
    }

    [Theory] // 14
    [InlineData(ReadingStatus.Reading)]
    [InlineData(ReadingStatus.WantToRead)]
    public async Task Completed_ToEarlierStatus_IsRejected(ReadingStatus target)
    {
        Seed(ReadingStatus.Completed, TotalPages, started: Earlier, finished: Earlier);

        AssertInvalid(await Put(target, 10), "status");
    }

    [Fact] // 15
    public async Task Completed_ToCompleted_IsRejectedAndRecordUnchanged()
    {
        Seed(ReadingStatus.Completed, TotalPages, started: Earlier, finished: Earlier);

        AssertInvalid(await Put(ReadingStatus.Completed, TotalPages), "status");

        var row = Assert.Single(_progress.Rows);
        Assert.Equal(Earlier, row.FinishedOn);
        Assert.Equal(0, _progress.WriteCount);
    }

    // ---- Date stamping and pinning (R3, R4) ----

    [Fact] // 16
    public async Task EnteringReading_StampsStartedOnToday_FinishedOnStaysNull()
    {
        Seed(ReadingStatus.WantToRead, 0);

        var result = await Put(ReadingStatus.Reading, 1);

        Assert.Equal(Today, result.Progress!.StartedOn);
        Assert.Null(result.Progress.FinishedOn);
    }

    [Fact] // 17
    public async Task EnteringCompleted_StampsFinishedOnToday_KeepsStartedOn()
    {
        Seed(ReadingStatus.Reading, 100, started: Earlier);

        var result = await Put(ReadingStatus.Completed);

        Assert.Equal(Today, result.Progress!.FinishedOn);
        Assert.Equal(Earlier, result.Progress.StartedOn);
    }

    [Fact] // 18
    public async Task EnteringCompleted_PinsPageToTotalPages()
    {
        Seed(ReadingStatus.Reading, 100, started: Earlier);

        var result = await Put(ReadingStatus.Completed, 120);

        Assert.Equal(TotalPages, result.Progress!.CurrentPage);
        Assert.Equal(TotalPages, Assert.Single(_progress.Rows).CurrentPage);
    }

    [Fact] // 19
    public async Task EnteringCompleted_WithOutOfBoundsPage_IsRejectedBeforePinning()
    {
        Seed(ReadingStatus.Reading, 100, started: Earlier);

        AssertInvalid(await Put(ReadingStatus.Completed, 999), "currentPage");
    }

    // ---- Persistence and lookup ----

    [Fact] // 20
    public async Task UnknownBook_ReturnsNotFound_ForGetAndPut()
    {
        Assert.Null(await _service.GetAsync(999));

        var result = await Put(ReadingStatus.Reading, 1, bookId: 999);
        Assert.Equal(ReadingProgressResultStatus.BookNotFound, result.Status);
    }

    [Fact] // 21
    public async Task Get_WithNoRecord_ReturnsDefaultAndWritesNothing()
    {
        var dto = await _service.GetAsync(BookId);

        Assert.NotNull(dto);
        Assert.Equal(ReadingStatus.WantToRead, dto!.Status);
        Assert.Equal(0, dto.CurrentPage);
        Assert.Null(dto.StartedOn);
        Assert.Null(dto.FinishedOn);
        Assert.Empty(_progress.Rows);
        Assert.Equal(0, _progress.WriteCount);
    }

    [Fact] // 22
    public async Task Dto_TotalPages_ComesFromBook()
    {
        Seed(ReadingStatus.Reading, 10, started: Earlier);

        var dto = await _service.GetAsync(BookId);

        Assert.Equal(TotalPages, dto!.TotalPages);
    }

    [Fact] // 23
    public async Task RejectedUpdate_LeavesStoredRecordUnchanged()
    {
        Seed(ReadingStatus.Reading, 10, started: Earlier);

        AssertInvalid(await Put(ReadingStatus.Reading, TotalPages + 1), "currentPage");

        var row = Assert.Single(_progress.Rows);
        Assert.Equal(10, row.CurrentPage);
        Assert.Equal(ReadingStatus.Reading, row.Status);
        Assert.Equal(Earlier, row.StartedOn);
        Assert.Equal(0, _progress.WriteCount);
    }

    [Fact] // 24
    public async Task TwoPuts_LeaveOneRow()
    {
        await Put(ReadingStatus.Reading, 10);
        await Put(ReadingStatus.Reading, 20);

        var row = Assert.Single(_progress.Rows);
        Assert.Equal(20, row.CurrentPage);
    }

    // ---- Fakes ----

    private sealed class FixedTimeProvider(DateOnly today) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(today.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
    }

    private sealed class InMemoryReadingProgressRepository : IReadingProgressRepository
    {
        private readonly List<ReadingProgress> _rows = [];
        private int _nextId = 1;

        public IReadOnlyList<ReadingProgress> Rows => _rows;

        /// <summary>Counts Add and Update calls, used to prove that reads and rejected updates don't write.</summary>
        public int WriteCount { get; private set; }

        public void Seed(ReadingProgress progress)
        {
            _rows.Add(progress);
            _nextId = progress.Id + 1;
        }

        public Task<ReadingProgress?> GetForBookAsync(int bookId, CancellationToken ct = default)
            => Task.FromResult(_rows.FirstOrDefault(p => p.BookId == bookId));

        public Task AddAsync(ReadingProgress progress, CancellationToken ct = default)
        {
            // Mirrors the unique index on BookId.
            if (_rows.Any(p => p.BookId == progress.BookId))
            {
                throw new InvalidOperationException($"Duplicate progress row for book {progress.BookId}.");
            }

            progress.Id = _nextId++;
            _rows.Add(progress);
            WriteCount++;
            return Task.CompletedTask;
        }

        public Task UpdateAsync(ReadingProgress progress, CancellationToken ct = default)
        {
            WriteCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryBookRepository : IBookRepository
    {
        private readonly List<Book> _books = [];

        public void Add(Book book) => _books.Add(book);

        public Task<Book?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(_books.FirstOrDefault(b => b.Id == id));

        public Task<IReadOnlyList<Book>> GetAllAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Book>>(_books);

        public Task<IReadOnlyList<Book>> SearchByTitleAsync(string term, CancellationToken ct = default)
            => throw new NotSupportedException();

        public Task AddAsync(Book book, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> UpdateAsync(Book book, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> DeleteAsync(int id, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
