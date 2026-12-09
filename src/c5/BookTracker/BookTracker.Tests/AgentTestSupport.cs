using System.Net;
using System.Text;
using Anthropic;
using BookTracker.Api.Options;
using BookTracker.Api.Tools;
using BookTracker.Core.Entities;
using BookTracker.Core.Interfaces;
using BookTracker.Core.Services;
using Microsoft.Extensions.Options;

namespace BookTracker.Tests;

/// <summary>Shared fakes for the agent tests: in-memory repositories and a fake Anthropic HTTP backend.</summary>
internal static class AgentTestSupport
{
    public static (BookTrackerTools Tools, InMemoryBooks Books, InMemoryProgress Progress) CreateTools(int totalPages = 300)
    {
        var books = new InMemoryBooks();
        var progress = new InMemoryProgress();
        books.Add(new Book
        {
            Id = 1,
            Title = "Dune",
            TotalPages = totalPages,
            Author = new Author { Id = 1, Name = "Frank Herbert" },
        });
        books.Add(new Book
        {
            Id = 2,
            Title = "Dune Messiah",
            TotalPages = 256,
            Author = new Author { Id = 1, Name = "Frank Herbert" },
        });
        books.Add(new Book
        {
            Id = 3,
            Title = "Clean Code",
            TotalPages = 464,
            Author = new Author { Id = 2, Name = "Robert C. Martin" },
        });
        var tools = new BookTrackerTools(
            new BookService(books, new NoAuthors()),
            new ReadingProgressService(progress, books));
        return (tools, books, progress);
    }

    public static AnthropicClient CreateClient(HttpMessageHandler handler)
        => new()
        {
            ApiKey = "test-key",
            BaseUrl = "http://fake.anthropic.test",
            HttpClient = new HttpClient(handler),
            MaxRetries = 0,
        };

    public static IOptions<AnthropicOptions> Options()
        => Microsoft.Extensions.Options.Options.Create(new AnthropicOptions
        {
            ApiKey = "test-key",
            Model = "test-model",
            MaxTokens = 512,
            SystemPrompt = "test system prompt",
        });

    public static string MessageJson(string stopReason, params string[] contentBlocks)
        => $$$"""
        {"id":"msg_1","type":"message","role":"assistant","model":"test-model",
         "content":[{{{string.Join(",", contentBlocks)}}}],
         "stop_reason":"{{{stopReason}}}","stop_sequence":null,
         "usage":{"input_tokens":1,"output_tokens":1}}
        """;

    public static string Text(string text) => $$$"""{"type":"text","text":"{{{text}}}"}""";

    public static string ToolUse(string id, string name, string inputJson)
        => "{\"type\":\"tool_use\",\"id\":\"" + id + "\",\"name\":\"" + name + "\",\"input\":" + inputJson + "}";

    public static string Sse(string eventName, string dataJson) => $"event: {eventName}\ndata: {dataJson}\n\n";

    public static string TextDeltaSse(string text) => Sse("content_block_delta",
        $$$"""{"type":"content_block_delta","index":0,"delta":{"type":"text_delta","text":"{{{text}}}"}}""");

    /// <summary>Returns queued responses in order and records every request body.</summary>
    public sealed class FakeAnthropicHandler : HttpMessageHandler
    {
        private readonly Queue<(string Body, string ContentType)> _responses = new();

        public List<string> RequestBodies { get; } = [];

        public List<Uri?> RequestUris { get; } = [];

        public FakeAnthropicHandler Json(string body) { _responses.Enqueue((body, "application/json")); return this; }

        public FakeAnthropicHandler EventStream(string body) { _responses.Enqueue((body, "text/event-stream")); return this; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            RequestUris.Add(request.RequestUri);
            RequestBodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct));
            if (!_responses.TryDequeue(out var next))
            {
                throw new InvalidOperationException("Unexpected extra request to the fake Anthropic backend.");
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(next.Body, Encoding.UTF8, next.ContentType),
            };
        }
    }

    public sealed class InMemoryBooks : IBookRepository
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

        Task IBookRepository.AddAsync(Book book, CancellationToken ct) { _books.Add(book); return Task.CompletedTask; }

        public Task<bool> UpdateAsync(Book book, CancellationToken ct = default) => Task.FromResult(true);

        public Task<bool> DeleteAsync(int id, CancellationToken ct = default)
            => Task.FromResult(_books.RemoveAll(b => b.Id == id) > 0);
    }

    public sealed class InMemoryProgress : IReadingProgressRepository
    {
        public List<ReadingProgress> Items { get; } = [];

        public Task<ReadingProgress?> GetForBookAsync(int bookId, CancellationToken ct = default)
            => Task.FromResult(Items.FirstOrDefault(p => p.BookId == bookId));

        public Task AddAsync(ReadingProgress progress, CancellationToken ct = default)
        {
            Items.Add(progress);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(ReadingProgress progress, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class NoAuthors : IAuthorRepository
    {
        public Task<IReadOnlyList<Author>> GetAllAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Author>>([]);
        public Task<Author?> GetByIdAsync(int id, CancellationToken ct = default) => Task.FromResult<Author?>(null);
        public Task AddAsync(Author author, CancellationToken ct = default) => Task.CompletedTask;
        public Task<bool> UpdateAsync(Author author, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> DeleteAsync(int id, CancellationToken ct = default) => Task.FromResult(false);
        public Task<bool> HasBooksAsync(int authorId, CancellationToken ct = default) => Task.FromResult(false);
    }
}
