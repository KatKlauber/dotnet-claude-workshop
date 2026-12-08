using BookTracker.Core.Dtos;
using BookTracker.Core.Entities;
using BookTracker.Core.Interfaces;

namespace BookTracker.Core.Services;

public class BookService : IBookService
{
    private readonly IBookRepository _books;
    private readonly IAuthorRepository _authors;

    /// <summary>Creates the service over the book and author repositories.</summary>
    public BookService(IBookRepository books, IAuthorRepository authors)
    {
        _books = books;
        _authors = authors;
    }

    /// <summary>Loads every book and maps each one to a <see cref="BookDto"/>.</summary>
    public async Task<IReadOnlyList<BookDto>> GetAllAsync(CancellationToken ct = default)
    {
        var books = await _books.GetAllAsync(ct);
        return books.Select(ToDto).ToList();
    }

    /// <summary>Loads one book and maps it to a <see cref="BookDto"/>, or returns <c>null</c> if it doesn't exist.</summary>
    public async Task<BookDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var book = await _books.GetByIdAsync(id, ct);
        return book is null ? null : ToDto(book);
    }

    /// <summary>Finds books whose title contains <paramref name="term"/> and maps them to DTOs.</summary>
    public async Task<IReadOnlyList<BookDto>> SearchAsync(string term, CancellationToken ct = default)
    {
        var books = await _books.SearchByTitleAsync(term, ct);
        return books.Select(ToDto).ToList();
    }

    /// <summary>
    /// Checks that the author exists, then saves a new book stamped with the current UTC time.
    /// Returns <see cref="BookMutationResult.AuthorNotFound"/> if the author is missing.
    /// </summary>
    public async Task<BookMutationResult> CreateAsync(CreateBookRequest request, CancellationToken ct = default)
    {
        var author = await _authors.GetByIdAsync(request.AuthorId, ct);
        if (author is null)
        {
            return BookMutationResult.AuthorNotFound();
        }

        var book = new Book
        {
            Title = request.Title,
            AuthorId = author.Id,
            Author = author,
            Isbn = request.Isbn,
            TotalPages = request.TotalPages,
            Genre = request.Genre,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        await _books.AddAsync(book, ct);
        return BookMutationResult.Ok(ToDto(book));
    }

    /// <summary>
    /// Overwrites a book's title, author, ISBN, page count and genre. Returns
    /// <see cref="BookMutationResult.BookNotFound"/> or <see cref="BookMutationResult.AuthorNotFound"/>
    /// when the book or the new author is missing.
    /// </summary>
    public async Task<BookMutationResult> UpdateAsync(int id, UpdateBookRequest request, CancellationToken ct = default)
    {
        var book = await _books.GetByIdAsync(id, ct);
        if (book is null)
        {
            return BookMutationResult.BookNotFound();
        }

        var author = await _authors.GetByIdAsync(request.AuthorId, ct);
        if (author is null)
        {
            return BookMutationResult.AuthorNotFound();
        }

        book.Title = request.Title;
        book.AuthorId = author.Id;
        book.Author = author;
        book.Isbn = request.Isbn;
        book.TotalPages = request.TotalPages;
        book.Genre = request.Genre;

        await _books.UpdateAsync(book, ct);
        return BookMutationResult.Ok(ToDto(book));
    }

    /// <summary>Deletes a book. Returns <c>false</c> if no book has that id.</summary>
    public Task<bool> DeleteAsync(int id, CancellationToken ct = default)
        => _books.DeleteAsync(id, ct);

    /// <summary>Maps a book entity to its API DTO. The book's <c>Author</c> must be loaded.</summary>
    private static BookDto ToDto(Book book) => new(
        book.Id,
        book.Title,
        new AuthorDto(book.Author!.Id, book.Author.Name),
        book.Isbn,
        book.TotalPages,
        book.Genre,
        book.CreatedAt);
}
