using System.Text.Json;
using Anthropic.Models.Beta.Messages;
using BookTracker.Core.Services;

namespace BookTracker.Api.Services;

/// <summary>
/// Read-only library tools Claude can call during a chat turn. Each tool is a thin adapter over the
/// existing Core services; results go back to Claude as JSON.
/// </summary>
public class LibraryTools
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IBookService _books;
    private readonly IAuthorService _authors;
    private readonly IReviewService _reviews;
    private readonly IReadingProgressService _progress;

    public LibraryTools(
        IBookService books, IAuthorService authors, IReviewService reviews, IReadingProgressService progress)
    {
        _books = books;
        _authors = authors;
        _reviews = reviews;
        _progress = progress;
    }

    public static IReadOnlyList<BetaToolUnion> Definitions { get; } =
    [
        Define(
            "search_books",
            "Search the user's library. Matches the query against title, author name and genre "
            + "(case-insensitive). Omit the query to list every book. Returns id, title, author, genre "
            + "and page count for each match.",
            new Dictionary<string, JsonElement>
            {
                ["query"] = Schema(new { type = "string", description = "Text to match. Optional." }),
            },
            required: []),
        Define(
            "get_book",
            "Get one book by id, with its reading progress (null if the user hasn't started it) and its "
            + "reviews, newest first. Use search_books first to find the id.",
            new Dictionary<string, JsonElement>
            {
                ["book_id"] = Schema(new { type = "integer", description = "The book's id." }),
            },
            required: ["book_id"]),
        Define(
            "list_reading_progress",
            "List reading progress for every book the user has a progress record for: status, current "
            + "page, percent complete and dates. Use for questions like \"what am I reading?\" or "
            + "\"what have I finished?\".",
            new Dictionary<string, JsonElement>(),
            required: []),
        Define(
            "list_authors",
            "List every author in the library.",
            new Dictionary<string, JsonElement>(),
            required: []),
    ];

    /// <summary>Runs a tool and returns its JSON result. Throws <see cref="ToolInputException"/> on bad input.</summary>
    public async Task<string> ExecuteAsync(
        string name, IReadOnlyDictionary<string, JsonElement> input, CancellationToken ct)
    {
        object? result = name switch
        {
            "search_books" => await SearchBooksAsync(OptionalString(input, "query"), ct),
            "get_book" => await GetBookAsync(RequiredInt(input, "book_id"), ct),
            "list_reading_progress" => await ListReadingProgressAsync(ct),
            "list_authors" => await _authors.GetAllAsync(ct),
            _ => throw new ToolInputException($"Unknown tool '{name}'."),
        };
        return JsonSerializer.Serialize(result, Json);
    }

    private async Task<object> SearchBooksAsync(string? query, CancellationToken ct)
    {
        var matches = string.IsNullOrWhiteSpace(query)
            ? await _books.GetAllAsync(ct)
            : await _books.SearchAsync(query, ct);

        return matches.Select(b => new { b.Id, b.Title, Author = b.Author.Name, b.Genre, b.TotalPages });
    }

    private async Task<object> GetBookAsync(int bookId, CancellationToken ct)
    {
        var book = await _books.GetByIdAsync(bookId, ct)
            ?? throw new ToolInputException($"No book with id {bookId}.");
        var progress = await _progress.GetForBookAsync(bookId, ct);
        var reviews = await _reviews.GetForBookAsync(bookId, ct);
        return new { Book = book, Progress = progress, Reviews = reviews };
    }

    private async Task<object> ListReadingProgressAsync(CancellationToken ct)
    {
        var books = await _books.GetAllAsync(ct);
        var rows = new List<object>();
        foreach (var book in books)
        {
            var p = await _progress.GetForBookAsync(book.Id, ct);
            if (p is not null)
            {
                rows.Add(new
                {
                    book.Id, book.Title, Author = book.Author.Name,
                    p.Status, p.CurrentPage, p.TotalPages, p.PercentComplete, p.StartedOn, p.FinishedOn,
                });
            }
        }
        return rows;
    }

    private static BetaToolUnion Define(
        string name, string description, Dictionary<string, JsonElement> properties, string[] required) =>
        new BetaTool
        {
            Name = name,
            Description = description,
            InputSchema = new() { Properties = properties, Required = required },
        };

    private static JsonElement Schema(object schema) => JsonSerializer.SerializeToElement(schema);

    private static string? OptionalString(IReadOnlyDictionary<string, JsonElement> input, string key) =>
        input.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int RequiredInt(IReadOnlyDictionary<string, JsonElement> input, string key) =>
        input.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i)
            ? i
            : throw new ToolInputException($"'{key}' must be an integer.");
}

/// <summary>Bad tool input; the message goes back to Claude as an error tool result.</summary>
public class ToolInputException(string message) : Exception(message);
