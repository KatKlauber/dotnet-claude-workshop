using BookTracker.Core.Entities;
using BookTracker.Core.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookTracker.Data.Repositories;

public class ReviewRepository : IReviewRepository
{
    private readonly BookTrackerDbContext _context;

    public ReviewRepository(BookTrackerDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Review>> GetByBookIdAsync(int bookId, CancellationToken ct = default)
        => await _context.Reviews
            .AsNoTracking()
            .Where(r => r.BookId == bookId)
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .ToListAsync(ct);
}
