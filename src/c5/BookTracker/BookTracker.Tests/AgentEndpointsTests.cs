using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BookTracker.Api.Services;
using BookTracker.Core.Dtos;
using BookTracker.Core.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BookTracker.Tests;

public class AgentEndpointsTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"booktracker-test-{Guid.NewGuid():N}.db");

    public void Dispose()
    {
        foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(_dbPath) + "*"))
        {
            try { File.Delete(f); } catch (IOException) { }
        }
    }

    private WebApplicationFactory<Program> CreateFactory(bool? useToolRunner = null, bool fakes = true)
        => new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:BookTracker", $"Data Source={_dbPath}");
            b.UseSetting("Anthropic:ApiKey", "test-key");
            if (useToolRunner is { } v)
            {
                b.UseSetting("Anthropic:UseToolRunner", v.ToString());
            }

            if (fakes)
            {
                b.ConfigureServices(s =>
                {
                    s.RemoveAll<IAgentService>();
                    s.RemoveAll<IStreamingService>();
                    s.AddScoped<IAgentService, FakeAgent>();
                    s.AddScoped<IStreamingService, FakeStreaming>();
                });
            }
        });

    private sealed class FakeAgent : IAgentService
    {
        public static string? LastMessage;

        public Task<AgentResult> RunAsync(string message, CancellationToken ct = default)
        {
            LastMessage = message;
            return Task.FromResult(new AgentResult("echo: " + message,
                [new AgentToolCall("find_book", "{}", "[]", false)]));
        }
    }

    private sealed class FakeStreaming : IStreamingService
    {
        public async IAsyncEnumerable<string> StreamAsync(
            string prompt, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            yield return "Hel";
            yield return "lo " + prompt;
            await Task.CompletedTask;
        }
    }

    [Fact]
    public async Task PostAgent_WithMessage_ReturnsOkWithResult()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/agent", new AgentRequest("find dune"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AgentResult>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal("echo: find dune", body!.Reply);
        Assert.Equal("find_book", Assert.Single(body.ToolCalls).Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task PostAgent_WithBlankMessage_ReturnsValidationProblem(string? message)
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/agent", new { message });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Message is required.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PostAgent_WithEmptyBody_ReturnsBadRequest()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/agent", new StringContent("", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetAgent_IsNotAllowed()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/agent");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task ChatStream_WritesSseFramesPerChunk()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/chat/stream?q=you");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("data: Hel\n\ndata: lo you\n\n", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ChatStream_WithoutQuery_ReturnsBadRequest()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/chat/stream");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(null, typeof(AgentService))]
    [InlineData(false, typeof(AgentService))]
    [InlineData(true, typeof(ToolRunnerAgentService))]
    public void UseToolRunner_SelectsAgentImplementation(bool? flag, Type expected)
    {
        using var factory = CreateFactory(flag, fakes: false);

        using var scope = factory.Services.CreateScope();
        var agent = scope.ServiceProvider.GetRequiredService<IAgentService>();

        Assert.IsType(expected, agent);
    }

    [Fact]
    public void Wiring_RegistersStreamingServiceByDefault()
    {
        using var factory = CreateFactory(fakes: false);

        using var scope = factory.Services.CreateScope();

        Assert.IsType<StreamingService>(scope.ServiceProvider.GetRequiredService<IStreamingService>());
    }
}
