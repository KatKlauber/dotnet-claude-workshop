using BookTracker.Core.Entities;
using BookTracker.Core.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookTracker.Data.Repositories;

public class AuthorRepository : IAuthorRepository
{
    private readonly BookTrackerDbContext _context;

    /// <summary>Creates the repository over the EF Core context.</summary>
    public AuthorRepository(BookTrackerDbContext context)
    {
        _context = context;
    }

    /// <summary>Loads all authors ordered by name, without change tracking.</summary>
    public async Task<IReadOnlyList<Author>> GetAllAsync(CancellationToken ct = default)
        => await _context.Authors.AsNoTracking().OrderBy(a => a.Name).ToListAsync(ct);

    /// <summary>Loads one author, or <c>null</c>. The result is tracked so callers can modify and save it.</summary>
    public async Task<Author?> GetByIdAsync(int id, CancellationToken ct = default)
        => await _context.Authors.FirstOrDefaultAsync(a => a.Id == id, ct);

    /// <summary>Inserts a new author and saves; EF sets the generated id on <paramref name="author"/>.</summary>
    public async Task AddAsync(Author author, CancellationToken ct = default)
    {
        _context.Authors.Add(author);
        await _context.SaveChangesAsync(ct);
    }

    /// <summary>Marks the author as modified and saves. Always returns <c>true</c>.</summary>
    public async Task<bool> UpdateAsync(Author author, CancellationToken ct = default)
    {
        _context.Authors.Update(author);
        await _context.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Deletes the author with the given id. Returns <c>false</c> if it doesn't exist.</summary>
    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        var author = await _context.Authors.FindAsync([id], ct);
        if (author is null)
        {
            return false;
        }

        _context.Authors.Remove(author);
        await _context.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Returns <c>true</c> if any book references the author.</summary>
    public Task<bool> HasBooksAsync(int authorId, CancellationToken ct = default)
        => _context.Books.AnyAsync(b => b.AuthorId == authorId, ct);
}
