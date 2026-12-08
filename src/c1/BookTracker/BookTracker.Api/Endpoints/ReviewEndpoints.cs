using BookTracker.Core.Dtos;
using BookTracker.Core.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BookTracker.Api.Endpoints;

public static class ReviewEndpoints
{
    public static IEndpointRouteBuilder MapReviewEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/books/{bookId:int}/reviews").WithTags("Reviews");

        group.MapGet("/", async Task<Results<Ok<IReadOnlyList<ReviewDto>>, NotFound, ValidationProblem>> (
            int bookId, IReviewService service, CancellationToken ct) =>
        {
            if (bookId <= 0)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["bookId"] = ["Book id must be a positive integer."],
                });
            }

            var reviews = await service.GetForBookAsync(bookId, ct);
            return reviews is null ? TypedResults.NotFound() : TypedResults.Ok(reviews);
        });

        return app;
    }
}
