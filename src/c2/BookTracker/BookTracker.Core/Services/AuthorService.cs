using BookTracker.Core.Dtos;
using BookTracker.Core.Entities;
using BookTracker.Core.Interfaces;

namespace BookTracker.Core.Services;

public class AuthorService : IAuthorService
{
    private readonly IAuthorRepository _repository;

    /// <summary>Creates the service over the author repository.</summary>
    public AuthorService(IAuthorRepository repository)
    {
        _repository = repository;
    }

    /// <summary>Loads every author and maps each one to an <see cref="AuthorDto"/>.</summary>
    public async Task<IReadOnlyList<AuthorDto>> GetAllAsync(CancellationToken ct = default)
    {
        var authors = await _repository.GetAllAsync(ct);
        return authors.Select(ToDto).ToList();
    }

    /// <summary>Loads one author and maps it to an <see cref="AuthorDto"/>, or returns <c>null</c> if it doesn't exist.</summary>
    public async Task<AuthorDto?> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var author = await _repository.GetByIdAsync(id, ct);
        return author is null ? null : ToDto(author);
    }

    /// <summary>Saves a new author from the request and returns it with its generated id.</summary>
    public async Task<AuthorDto> CreateAsync(CreateAuthorRequest request, CancellationToken ct = default)
    {
        var author = new Author { Name = request.Name };
        await _repository.AddAsync(author, ct);
        return ToDto(author);
    }

    /// <summary>Changes an author's name. Returns <c>null</c> if no author has that id.</summary>
    public async Task<AuthorDto?> UpdateAsync(int id, UpdateAuthorRequest request, CancellationToken ct = default)
    {
        var author = await _repository.GetByIdAsync(id, ct);
        if (author is null)
        {
            return null;
        }

        author.Name = request.Name;
        await _repository.UpdateAsync(author, ct);
        return ToDto(author);
    }

    /// <summary>
    /// Deletes an author unless they're missing (<see cref="AuthorDeleteStatus.NotFound"/>) or still
    /// have books (<see cref="AuthorDeleteStatus.HasBooks"/>).
    /// </summary>
    public async Task<AuthorDeleteStatus> DeleteAsync(int id, CancellationToken ct = default)
    {
        var author = await _repository.GetByIdAsync(id, ct);
        if (author is null)
        {
            return AuthorDeleteStatus.NotFound;
        }

        if (await _repository.HasBooksAsync(id, ct))
        {
            return AuthorDeleteStatus.HasBooks;
        }

        await _repository.DeleteAsync(id, ct);
        return AuthorDeleteStatus.Deleted;
    }

    /// <summary>Maps an author entity to its API DTO.</summary>
    private static AuthorDto ToDto(Author author) => new(author.Id, author.Name);
}
