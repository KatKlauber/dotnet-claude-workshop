using BookTracker.Core.Entities;
using BookTracker.Core.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookTracker.Data.Repositories;

public class BookRepository : IBookRepository
{
    private readonly BookTrackerDbContext _context;

    /// <summary>Creates the repository over the EF Core context.</summary>
    public BookRepository(BookTrackerDbContext context)
    {
        _context = context;
    }

    /// <summary>Loads all books with their authors, ordered by title, without change tracking.</summary>
    public async Task<IReadOnlyList<Book>> GetAllAsync(CancellationToken ct = default)
        => await _context.Books.AsNoTracking().Include(b => b.Author).OrderBy(b => b.Title).ToListAsync(ct);

    /// <summary>
    /// Loads one book with its author, or <c>null</c>. The result is tracked so callers can modify
    /// and save it.
    /// </summary>
    public async Task<Book?> GetByIdAsync(int id, CancellationToken ct = default)
        => await _context.Books.Include(b => b.Author).FirstOrDefaultAsync(b => b.Id == id, ct);

    /// <summary>
    /// Finds books whose title contains <paramref name="term"/>, ordered by title.
    /// The SQL is built by string concatenation, so it is open to SQL injection.
    /// </summary>
    public async Task<IReadOnlyList<Book>> SearchByTitleAsync(string term, CancellationToken ct = default)
    {
        var sql = $"SELECT * FROM Books WHERE Title LIKE '%{term}%'";
        return await _context.Books.FromSqlRaw(sql).Include(b => b.Author).OrderBy(b => b.Title).AsNoTracking().ToListAsync(ct);
    }

    /// <summary>Inserts a new book and saves; EF sets the generated id on <paramref name="book"/>.</summary>
    public async Task AddAsync(Book book, CancellationToken ct = default)
    {
        _context.Books.Add(book);
        await _context.SaveChangesAsync(ct);
    }

    /// <summary>Marks the book as modified and saves. Always returns <c>true</c>.</summary>
    public async Task<bool> UpdateAsync(Book book, CancellationToken ct = default)
    {
        _context.Books.Update(book);
        await _context.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Deletes the book with the given id. Returns <c>false</c> if it doesn't exist.</summary>
    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        var book = await _context.Books.FindAsync([id], ct);
        if (book is null)
        {
            return false;
        }

        _context.Books.Remove(book);
        await _context.SaveChangesAsync(ct);
        return true;
    }
}
