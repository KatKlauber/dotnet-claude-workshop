using BookTracker.Core.Dtos;
namespace BookTracker.Core.Services;
public interface IStreamingService
{
    IAsyncEnumerable<string> StreamAsync(string prompt, CancellationToken ct = default);
}
