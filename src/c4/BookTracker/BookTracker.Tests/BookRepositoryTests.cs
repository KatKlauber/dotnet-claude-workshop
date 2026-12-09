using BookTracker.Core.Entities;
using BookTracker.Data;
using BookTracker.Data.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BookTracker.Tests;

/// <summary>
/// Runs the search query against real SQLite (in memory, with the seed data) so the generated SQL is what's tested.
/// </summary>
public sealed class BookRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly BookTrackerDbContext _context;
    private readonly BookRepository _repository;

    public BookRepositoryTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _context = new BookTrackerDbContext(
            new DbContextOptionsBuilder<BookTrackerDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _repository = new BookRepository(_context);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Theory]
    [InlineData("' OR 1=1 --")]
    [InlineData("'; DROP TABLE Books; --")]
    [InlineData("%' UNION SELECT * FROM Books --")]
    public async Task SearchAsync_WithSqlInjectionAttempt_ReturnsNothingAndLeavesDataIntact(string term)
    {
        var results = await _repository.SearchAsync(term);

        Assert.Empty(results);
        Assert.Equal(5, (await _repository.GetAllAsync()).Count);
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    public async Task SearchAsync_WithLikeWildcard_MatchesOnlyTheLiteralCharacter(string term)
    {
        Assert.Empty(await _repository.SearchAsync(term));
    }

    [Fact]
    public async Task SearchAsync_WithLiteralWildcardInTitle_FindsIt()
    {
        _context.Books.Add(new Book { Title = "100% Done_Right", AuthorId = 1, TotalPages = 10, CreatedAt = DateTimeOffset.UtcNow });
        await _context.SaveChangesAsync();

        var results = await _repository.SearchAsync("0% Done_R");

        Assert.Equal("100% Done_Right", Assert.Single(results).Title);
    }

    [Theory]
    [InlineData("dune", "Dune")]                     // title, different case
    [InlineData("Herbert", "Dune")]                  // author name
    [InlineData("fantasy", "The Name of the Wind")]  // genre
    public async Task SearchAsync_MatchesTitleAuthorOrGenre(string term, string expectedTitle)
    {
        var results = await _repository.SearchAsync(term);

        var book = Assert.Single(results);
        Assert.Equal(expectedTitle, book.Title);
        Assert.NotNull(book.Author);
    }
}
