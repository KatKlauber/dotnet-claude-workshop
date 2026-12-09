using BookTracker.Core.Dtos;
namespace BookTracker.Core.Services;
public interface IAgentService
{
    Task<AgentResult> RunAsync(string message, CancellationToken ct = default);
}
