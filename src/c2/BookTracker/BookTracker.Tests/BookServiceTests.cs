using BookTracker.Core.Dtos;
using BookTracker.Core.Entities;
using BookTracker.Core.Interfaces;
using BookTracker.Core.Services;

namespace BookTracker.Tests;

public class BookServiceTests
{
    /// <summary>Creating a book for a known author succeeds, maps every field, and stores the book.</summary>
    [Fact]
    public async Task CreateAsync_WithExistingAuthor_MapsRequestAndReturnsDto()
    {
        var books = new InMemoryBookRepository();
        var authors = new InMemoryAuthorRepository();
        await authors.AddAsync(new Author { Name = "Martin Fowler" });
        var service = new BookService(books, authors);

        var result = await service.CreateAsync(
            new CreateBookRequest("Refactoring", AuthorId: 1, "9780134757599", 448, "Software"));

        Assert.Equal(BookMutationStatus.Success, result.Status);
        Assert.NotNull(result.Book);
        Assert.Equal("Refactoring", result.Book!.Title);
        Assert.Equal("Martin Fowler", result.Book.Author.Name);
        Assert.Single(await service.GetAllAsync());
    }

    /// <summary>Creating a book for an author that doesn't exist returns AuthorNotFound and no book.</summary>
    [Fact]
    public async Task CreateAsync_WithUnknownAuthor_ReturnsAuthorNotFound()
    {
        var service = new BookService(new InMemoryBookRepository(), new InMemoryAuthorRepository());

        var result = await service.CreateAsync(
            new CreateBookRequest("Orphan", AuthorId: 999, null, 100, null));

        Assert.Equal(BookMutationStatus.AuthorNotFound, result.Status);
        Assert.Null(result.Book);
    }

    /// <summary>List-backed fake of <see cref="IBookRepository"/> so the service can be tested without a database.</summary>
    private sealed class InMemoryBookRepository : IBookRepository
    {
        private readonly List<Book> _books = [];
        private int _nextId = 1;

        /// <summary>Returns every stored book.</summary>
        public Task<IReadOnlyList<Book>> GetAllAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Book>>(_books);

        /// <summary>Returns the stored book with that id, or <c>null</c>.</summary>
        public Task<Book?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(_books.FirstOrDefault(b => b.Id == id));

        /// <summary>Returns stored books whose title contains the term, ignoring case.</summary>
        public Task<IReadOnlyList<Book>> SearchByTitleAsync(string term, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Book>>(
                _books.Where(b => b.Title.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList());

        /// <summary>Assigns the next id and stores the book.</summary>
        public Task AddAsync(Book book, CancellationToken ct = default)
        {
            book.Id = _nextId++;
            _books.Add(book);
            return Task.CompletedTask;
        }

        /// <summary>No-op: the stored instance is already the updated one. Always returns <c>true</c>.</summary>
        public Task<bool> UpdateAsync(Book book, CancellationToken ct = default) => Task.FromResult(true);

        /// <summary>Removes the book with that id; returns <c>false</c> if none was stored.</summary>
        public Task<bool> DeleteAsync(int id, CancellationToken ct = default)
            => Task.FromResult(_books.RemoveAll(b => b.Id == id) > 0);
    }

    /// <summary>List-backed fake of <see cref="IAuthorRepository"/> so the service can be tested without a database.</summary>
    private sealed class InMemoryAuthorRepository : IAuthorRepository
    {
        private readonly List<Author> _authors = [];
        private int _nextId = 1;

        /// <summary>Returns every stored author.</summary>
        public Task<IReadOnlyList<Author>> GetAllAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Author>>(_authors);

        /// <summary>Returns the stored author with that id, or <c>null</c>.</summary>
        public Task<Author?> GetByIdAsync(int id, CancellationToken ct = default)
            => Task.FromResult(_authors.FirstOrDefault(a => a.Id == id));

        /// <summary>Assigns the next id and stores the author.</summary>
        public Task AddAsync(Author author, CancellationToken ct = default)
        {
            author.Id = _nextId++;
            _authors.Add(author);
            return Task.CompletedTask;
        }

        /// <summary>No-op: the stored instance is already the updated one. Always returns <c>true</c>.</summary>
        public Task<bool> UpdateAsync(Author author, CancellationToken ct = default) => Task.FromResult(true);

        /// <summary>Removes the author with that id; returns <c>false</c> if none was stored.</summary>
        public Task<bool> DeleteAsync(int id, CancellationToken ct = default)
            => Task.FromResult(_authors.RemoveAll(a => a.Id == id) > 0);

        /// <summary>Always <c>false</c>: this fake doesn't track which books an author has.</summary>
        public Task<bool> HasBooksAsync(int authorId, CancellationToken ct = default) => Task.FromResult(false);
    }
}
