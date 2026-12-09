using BookTracker.Mcp.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace BookTracker.Tests.Mcp;

public class McpAuthTests
{
    private static async Task<(DefaultHttpContext Context, bool NextCalled)> RunAsync(string? apiKey, string? authorization)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(apiKey is null ? [] : new Dictionary<string, string?> { ["Mcp:ApiKey"] = apiKey })
            .Build();
        var nextCalled = false;
        var auth = new McpAuth(_ => { nextCalled = true; return Task.CompletedTask; }, config);
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        if (authorization is not null)
        {
            context.Request.Headers.Authorization = authorization;
        }

        await auth.InvokeAsync(context);
        return (context, nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_NoKeyConfigured_PassesThrough()
    {
        var (context, nextCalled) = await RunAsync(apiKey: null, authorization: null);

        Assert.True(nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_KeyConfigured_MissingHeader_Returns401()
    {
        var (context, nextCalled) = await RunAsync("secret", authorization: null);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_KeyConfigured_WrongKey_Returns401()
    {
        var (context, nextCalled) = await RunAsync("secret", "Bearer nope");

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_KeyConfigured_WrongScheme_Returns401()
    {
        var (context, nextCalled) = await RunAsync("secret", "Basic secret");

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_KeyConfigured_CorrectKey_PassesThrough()
    {
        var (context, nextCalled) = await RunAsync("secret", "Bearer secret");

        Assert.True(nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }
}
