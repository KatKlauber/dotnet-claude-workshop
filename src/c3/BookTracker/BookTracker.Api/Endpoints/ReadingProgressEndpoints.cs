using BookTracker.Core.Dtos;
using BookTracker.Core.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BookTracker.Api.Endpoints;

public static class ReadingProgressEndpoints
{
    public static IEndpointRouteBuilder MapReadingProgressEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/books/{id:int}/reading-progress").WithTags("ReadingProgress");

        group.MapGet("/", async Task<Results<Ok<ReadingProgressDto>, NotFound>> (
            int id, IReadingProgressService service, CancellationToken ct) =>
        {
            var progress = await service.GetAsync(id, ct);
            return progress is null ? TypedResults.NotFound() : TypedResults.Ok(progress);
        });

        group.MapPut("/", async Task<Results<Ok<ReadingProgressDto>, NotFound, ValidationProblem>> (
            int id, UpdateReadingProgressRequest request, IReadingProgressService service, CancellationToken ct) =>
        {
            var result = await service.UpdateAsync(id, request, ct);
            return result.Status switch
            {
                ReadingProgressResultStatus.Success => TypedResults.Ok(result.Progress!),
                ReadingProgressResultStatus.BookNotFound => TypedResults.NotFound(),
                _ => TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    [result.ErrorField!] = [result.Error!],
                }),
            };
        });

        return app;
    }
}
