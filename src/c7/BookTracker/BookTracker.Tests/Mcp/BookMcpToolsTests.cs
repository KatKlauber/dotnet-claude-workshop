#pragma warning disable MCPEXP002 // subclassing McpServer is the only way to fake IsMrtrSupported
using System.Text.Json;
using BookTracker.Core.Dtos;
using BookTracker.Core.Services;
using BookTracker.Mcp.Security;
using BookTracker.Mcp.Tools;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace BookTracker.Tests.Mcp;

/// <summary>
/// Calls the tool methods directly with fakes. add_book's elicitation is a two-pass (MRTR) flow: the
/// first call throws InputRequiredException carrying a request state, and the retry carries the user's
/// answer plus that state in the request params. The tests drive both passes through that seam.
/// </summary>
public class BookMcpToolsTests
{
    private static readonly BookDto Dune = new(1, "Dune", new AuthorDto(1, "Frank Herbert"), null, 412, "SciFi", DateTimeOffset.UnixEpoch);

    private readonly BookMcpTools _tools = new();
    private readonly FakeBooks _books = new();
    private readonly FakeProgress _progress = new();
    private readonly RecordingLogger _log = new();
    private AuditLogger Audit => new(_log);

    // ---- search_books ----

    [Fact]
    public async Task SearchBooks_WithMatches_ReturnsJsonOfBooks()
    {
        _books.Existing.Add(Dune);

        var json = await _tools.SearchBooks(_books, Audit, "dun", CancellationToken.None);

        using var doc = JsonDocument.Parse(json);
        var item = Assert.Single(doc.RootElement.EnumerateArray());
        Assert.Equal("Dune", item.GetProperty("Title").GetString());
        Assert.Contains(_log.Entries, e => e.Contains("search_books"));
    }

    [Fact]
    public async Task SearchBooks_NoMatches_ReturnsEmptyArray()
    {
        _books.Existing.Add(Dune);

        var json = await _tools.SearchBooks(_books, Audit, "zzz", CancellationToken.None);

        Assert.Equal("[]", json);
    }

    [Fact]
    public async Task SearchBooks_BlankQuery_ReturnsError()
    {
        var result = await _tools.SearchBooks(_books, Audit, "  ", CancellationToken.None);

        Assert.StartsWith("Error:", result);
        Assert.Equal(0, _books.SearchCalls);
    }

    // ---- get_reading_progress ----

    [Fact]
    public async Task GetReadingProgress_Present_ReturnsProgressJson()
    {
        _progress.Items[1] = new ReadingProgressDto(1, 100, 400, "Reading", null, null, 25);

        var json = await _tools.GetReadingProgress(_progress, Audit, 1, CancellationToken.None);

        using var doc = JsonDocument.Parse(json);
        Assert.Equal(25, doc.RootElement.GetProperty("PercentComplete").GetInt32());
        Assert.Equal("Reading", doc.RootElement.GetProperty("Status").GetString());
    }

    [Fact]
    public async Task GetReadingProgress_Absent_ReturnsNullJson()
    {
        var json = await _tools.GetReadingProgress(_progress, Audit, 42, CancellationToken.None);

        Assert.Equal("null", json);
        Assert.Contains(_log.Entries, e => e.Contains("get_reading_progress"));
    }

    // ---- add_book ----

    [Fact]
    public async Task AddBook_FirstCall_AsksForConfirmation_AndWritesNothing()
    {
        var ex = await Assert.ThrowsAsync<InputRequiredException>(
            () => AddAsync(FirstPass(), "Dune", 1, 412));

        Assert.NotNull(ex.Result.InputRequests);
        Assert.Single(ex.Result.InputRequests!);
        Assert.False(string.IsNullOrEmpty(ex.Result.RequestState));
        Assert.Empty(_books.Created);
    }

    [Fact]
    public async Task AddBook_ClientCannotConfirm_NothingWrittenAndDeclinedAudited()
    {
        var result = await AddAsync(new FakeServer(mrtr: false), null, "Dune", 1, 412);

        Assert.StartsWith("Not added:", result);
        Assert.Empty(_books.Created);
        Assert.Contains(_log.Entries, e => e.StartsWith("Warning") && e.Contains("declined"));
    }

    [Fact]
    public async Task AddBook_Confirmed_WritesBook_AndAuditsConfirmation()
    {
        var state = await GetStateAsync("Dune", 1, 412);

        var result = await AddAsync(Answer(state, accept: true, confirm: true), "Dune", 1, 412);

        var created = Assert.Single(_books.Created);
        Assert.Equal(new CreateBookRequest("Dune", 1, null, 412, null), created);
        using var doc = JsonDocument.Parse(result);
        Assert.Equal("Dune", doc.RootElement.GetProperty("Title").GetString());
        Assert.Contains(_log.Entries, e => e.Contains("write confirmed"));
    }

    [Fact]
    public async Task AddBook_Declined_WritesNothing_AndAuditsDecline()
    {
        var state = await GetStateAsync("Dune", 1, 412);

        var result = await AddAsync(Answer(state, accept: true, confirm: false), "Dune", 1, 412);

        Assert.StartsWith("Not added:", result);
        Assert.Empty(_books.Created);
        Assert.Contains(_log.Entries, e => e.StartsWith("Warning") && e.Contains("declined"));
    }

    [Fact]
    public async Task AddBook_UserCancelsForm_FailsClosed()
    {
        var state = await GetStateAsync("Dune", 1, 412);

        var result = await AddAsync(Answer(state, accept: false, confirm: true), "Dune", 1, 412);

        Assert.StartsWith("Not added:", result);
        Assert.Empty(_books.Created);
    }

    [Fact]
    public async Task AddBook_ConfirmationForDifferentArguments_AsksAgain()
    {
        var state = await GetStateAsync("Dune", 1, 412);

        // Same yes, but the retried call is for a different book: must not be reused.
        await Assert.ThrowsAsync<InputRequiredException>(
            () => AddAsync(Answer(state, accept: true, confirm: true), "Other Book", 1, 100));

        Assert.Empty(_books.Created);
    }

    [Fact]
    public async Task AddBook_ConfirmedButUnknownAuthor_ReturnsError_AndWritesNothing()
    {
        var state = await GetStateAsync("Orphan", 999, 100);
        _books.AuthorExists = false;

        var result = await AddAsync(Answer(state, accept: true, confirm: true), "Orphan", 999, 100);

        Assert.Equal("Error: author 999 does not exist.", result);
        Assert.Empty(_books.Created);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddBook_BlankTitle_ReturnsError_WithoutAskingOrWriting(string title)
    {
        var result = await AddAsync(FirstPass(), title, 1, 100);

        Assert.StartsWith("Error:", result);
        Assert.Empty(_books.Created);
    }

    [Fact]
    public async Task AddBook_NegativePages_ReturnsError_WithoutAskingOrWriting()
    {
        var result = await AddAsync(FirstPass(), "Dune", 1, -5);

        Assert.StartsWith("Error:", result);
        Assert.Empty(_books.Created);
    }

    // ---- helpers ----

    private static FakeServer FirstPass() => new(mrtr: true);

    private Task<string> AddAsync(FakeServer server, string title, int authorId, int pages)
        => AddAsync(server, null, title, authorId, pages);

    private Task<string> AddAsync(FakeServer server, CallToolRequestParams? parms, string title, int authorId, int pages)
    {
        var context = new RequestContext<CallToolRequestParams>(server, new JsonRpcRequest { Method = "tools/call" })
        {
            Params = parms ?? server.Params ?? new CallToolRequestParams { Name = "add_book" },
        };
        return _tools.AddBook(server, context, _books, Audit, title, authorId, pages, null, null, CancellationToken.None);
    }

    private async Task<string> GetStateAsync(string title, int authorId, int pages)
    {
        var ex = await Assert.ThrowsAsync<InputRequiredException>(() => AddAsync(FirstPass(), title, authorId, pages));
        return ex.Result.RequestState!;
    }

    private static FakeServer Answer(string state, bool accept, bool confirm)
    {
        var result = new ElicitResult
        {
            Action = accept ? "accept" : "cancel",
            Content = accept
                ? new Dictionary<string, JsonElement> { ["confirm"] = JsonSerializer.SerializeToElement(confirm) }
                : null,
        };
        return new FakeServer(mrtr: true)
        {
            Params = new CallToolRequestParams
            {
                Name = "add_book",
                RequestState = state,
                InputResponses = new Dictionary<string, InputResponse>
                {
                    ["confirm_write"] = InputResponse.FromElicitResult(result),
                },
            },
        };
    }

    private sealed class FakeServer : McpServer
    {
        private readonly bool _mrtr;
        public FakeServer(bool mrtr) { _mrtr = mrtr; }
        public CallToolRequestParams? Params { get; init; }
        public override bool IsMrtrSupported => _mrtr;

        // The tool only reads IsMrtrSupported; everything else on the abstract server is inert.
        public override ClientCapabilities? ClientCapabilities => null;
        public override Implementation? ClientInfo => null;
        public override McpServerOptions ServerOptions => new();
        public override IServiceProvider? Services => null;
        public override LoggingLevel? LoggingLevel => null;
        public override string? SessionId => null;
        public override string? NegotiatedProtocolVersion => null;
        public override Task RunAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public override Task SendMessageAsync(JsonRpcMessage message, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
        public override Task<JsonRpcResponse> SendRequestAsync(JsonRpcRequest request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
        public override IAsyncDisposable RegisterNotificationHandler(
            string method, Func<JsonRpcNotification, CancellationToken, ValueTask> handler)
            => throw new NotSupportedException();
        public override ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeBooks : IBookService
    {
        public List<BookDto> Existing { get; } = [];
        public List<CreateBookRequest> Created { get; } = [];
        public bool AuthorExists { get; set; } = true;
        public int SearchCalls { get; private set; }

        public Task<IReadOnlyList<BookDto>> SearchAsync(string term, CancellationToken ct = default)
        {
            SearchCalls++;
            return Task.FromResult<IReadOnlyList<BookDto>>(
                Existing.Where(b => b.Title.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList());
        }

        public Task<BookMutationResult> CreateAsync(CreateBookRequest request, CancellationToken ct = default)
        {
            if (!AuthorExists)
            {
                return Task.FromResult(BookMutationResult.AuthorNotFound());
            }

            Created.Add(request);
            return Task.FromResult(BookMutationResult.Ok(new BookDto(
                Created.Count, request.Title, new AuthorDto(request.AuthorId, "Author"),
                request.Isbn, request.TotalPages, request.Genre, DateTimeOffset.UnixEpoch)));
        }

        public Task<IReadOnlyList<BookDto>> GetAllAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<BookDto?> GetByIdAsync(int id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<BookMutationResult> UpdateAsync(int id, UpdateBookRequest request, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> DeleteAsync(int id, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class FakeProgress : IReadingProgressService
    {
        public Dictionary<int, ReadingProgressDto> Items { get; } = [];

        public Task<ReadingProgressDto?> GetForBookAsync(int bookId, CancellationToken ct = default)
            => Task.FromResult(Items.GetValueOrDefault(bookId));

        public Task<ReadingProgressDto> UpdateAsync(int bookId, UpdateReadingProgressRequest request, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    private sealed class RecordingLogger : ILogger<AuditLogger>
    {
        public List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Entries.Add($"{logLevel}: {formatter(state, exception)}");
    }
}
