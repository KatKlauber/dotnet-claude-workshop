using System.Text.Json;
using BookTracker.Api.Services;
using BookTracker.Core.Services;
using static BookTracker.Tests.AgentTestSupport;

namespace BookTracker.Tests;

/// <summary>
/// Runs both agent implementations (manual loop and SDK tool runner) against a fake Anthropic HTTP
/// backend, so no API key or network is needed.
/// </summary>
public class AgentServiceTests
{
    public enum Impl { Manual, ToolRunner }

    private static IAgentService Create(Impl impl, FakeAnthropicHandler handler, out InMemoryProgress progress)
    {
        var (tools, _, p) = CreateTools();
        progress = p;
        var client = CreateClient(handler);
        return impl == Impl.Manual
            ? new AgentService(client, Options(), tools)
            : new ToolRunnerAgentService(client, Options(), tools);
    }

    [Theory]
    [InlineData(Impl.Manual)]
    [InlineData(Impl.ToolRunner)]
    public async Task RunAsync_EndTurnImmediately_ReturnsTextWithNoToolCalls(Impl impl)
    {
        var handler = new FakeAnthropicHandler().Json(MessageJson("end_turn", Text("Hello there")));
        var agent = Create(impl, handler, out _);

        var result = await agent.RunAsync("hi");

        Assert.Equal("Hello there", result.Reply);
        Assert.Empty(result.ToolCalls);
        Assert.Single(handler.RequestBodies);
    }

    [Theory]
    [InlineData(Impl.Manual)]
    [InlineData(Impl.ToolRunner)]
    public async Task RunAsync_ToolUseThenEndTurn_DispatchesToolAndReturnsFinalAnswer(Impl impl)
    {
        var handler = new FakeAnthropicHandler()
            .Json(MessageJson("tool_use", ToolUse("toolu_1", "find_book", """{"query":"clean"}""")))
            .Json(MessageJson("end_turn", Text("Found Clean Code")));
        var agent = Create(impl, handler, out _);

        var result = await agent.RunAsync("find clean");

        Assert.Equal("Found Clean Code", result.Reply);
        var call = Assert.Single(result.ToolCalls);
        Assert.Equal("find_book", call.Name);
        Assert.False(call.IsError);
        Assert.Contains("Clean Code", call.Result);
        Assert.Contains("clean", call.Input);

        // Second request carries the tool_result for the right tool_use id.
        Assert.Equal(2, handler.RequestBodies.Count);
        Assert.Contains("tool_result", handler.RequestBodies[1]);
        Assert.Contains("toolu_1", handler.RequestBodies[1]);
    }

    [Theory]
    [InlineData(Impl.Manual)]
    [InlineData(Impl.ToolRunner)]
    public async Task RunAsync_FirstRequest_SendsModelSystemPromptAndToolDefinitions(Impl impl)
    {
        var handler = new FakeAnthropicHandler().Json(MessageJson("end_turn", Text("ok")));
        var agent = Create(impl, handler, out _);

        await agent.RunAsync("hi");

        using var doc = JsonDocument.Parse(handler.RequestBodies[0]);
        var root = doc.RootElement;
        Assert.Equal("test-model", root.GetProperty("model").GetString());
        Assert.Equal(512, root.GetProperty("max_tokens").GetInt32());
        Assert.Contains("test system prompt", root.GetProperty("system").GetRawText());
        var toolNames = root.GetProperty("tools").EnumerateArray().Select(t => t.GetProperty("name").GetString()).ToArray();
        Assert.Equal(["find_book", "get_reading_progress", "update_reading_progress"], toolNames);
        Assert.Contains("hi", root.GetProperty("messages").GetRawText());
    }

    [Theory]
    [InlineData(Impl.Manual)]
    [InlineData(Impl.ToolRunner)]
    public async Task RunAsync_ToolWritesProgress_PersistsViaRealServices(Impl impl)
    {
        var handler = new FakeAnthropicHandler()
            .Json(MessageJson("tool_use", ToolUse("toolu_1", "update_reading_progress",
                """{"bookId":1,"currentPage":42,"status":"Reading"}""")))
            .Json(MessageJson("end_turn", Text("Updated")));
        var agent = Create(impl, handler, out var progress);

        var result = await agent.RunAsync("start dune");

        var saved = Assert.Single(progress.Items);
        Assert.Equal(42, saved.CurrentPage);
        Assert.False(Assert.Single(result.ToolCalls).IsError);
    }

    [Theory]
    [InlineData(Impl.Manual)]
    [InlineData(Impl.ToolRunner)]
    public async Task RunAsync_ToolRuleViolation_IsReportedAsErrorAndLoopContinues(Impl impl)
    {
        var handler = new FakeAnthropicHandler()
            .Json(MessageJson("tool_use", ToolUse("toolu_1", "update_reading_progress",
                """{"bookId":1,"currentPage":5,"status":"Completed"}""")))
            .Json(MessageJson("end_turn", Text("Cannot do that")));
        var agent = Create(impl, handler, out var progress);

        var result = await agent.RunAsync("finish dune");

        Assert.Equal("Cannot do that", result.Reply);
        var call = Assert.Single(result.ToolCalls);
        Assert.True(call.IsError);
        Assert.StartsWith("Error: ", call.Result);
        Assert.Empty(progress.Items);
        Assert.Contains("\"is_error\":true", handler.RequestBodies[1].Replace(" ", ""));
    }

    [Theory]
    [InlineData(Impl.Manual)]
    [InlineData(Impl.ToolRunner)]
    public async Task RunAsync_BadToolInput_IsReportedAsErrorNotCrash(Impl impl)
    {
        var handler = new FakeAnthropicHandler()
            .Json(MessageJson("tool_use", ToolUse("toolu_1", "get_reading_progress", "{}")))
            .Json(MessageJson("end_turn", Text("Sorry")));
        var agent = Create(impl, handler, out _);

        var result = await agent.RunAsync("progress?");

        Assert.True(Assert.Single(result.ToolCalls).IsError);
        Assert.Equal("Sorry", result.Reply);
    }

    [Fact]
    public async Task RunAsync_Manual_UnknownToolName_ReturnsUnknownToolResultToModel()
    {
        var handler = new FakeAnthropicHandler()
            .Json(MessageJson("tool_use", ToolUse("toolu_1", "delete_everything", "{}")))
            .Json(MessageJson("end_turn", Text("ok")));
        var agent = Create(Impl.Manual, handler, out _);

        var result = await agent.RunAsync("x");

        var call = Assert.Single(result.ToolCalls);
        Assert.Equal("Unknown tool: delete_everything", call.Result);
        Assert.False(call.IsError);
    }

    [Fact]
    public async Task RunAsync_Manual_MultipleToolUseBlocks_AllExecutedAndResultsBatched()
    {
        var handler = new FakeAnthropicHandler()
            .Json(MessageJson("tool_use",
                ToolUse("toolu_1", "find_book", """{"query":"dune"}"""),
                ToolUse("toolu_2", "get_reading_progress", """{"bookId":1}""")))
            .Json(MessageJson("end_turn", Text("done")));
        var agent = Create(Impl.Manual, handler, out _);

        var result = await agent.RunAsync("x");

        Assert.Equal(["find_book", "get_reading_progress"], result.ToolCalls.Select(c => c.Name).ToArray());
        Assert.Contains("toolu_1", handler.RequestBodies[1]);
        Assert.Contains("toolu_2", handler.RequestBodies[1]);
    }

    [Fact]
    public async Task RunAsync_Manual_EchoesThinkingBlockBackUnchanged()
    {
        var thinking = """{"type":"thinking","thinking":"hmm","signature":"sig123"}""";
        var handler = new FakeAnthropicHandler()
            .Json(MessageJson("tool_use", thinking, ToolUse("toolu_1", "find_book", """{"query":"dune"}""")))
            .Json(MessageJson("end_turn", Text("done")));
        var agent = Create(Impl.Manual, handler, out _);

        await agent.RunAsync("x");

        Assert.Contains("sig123", handler.RequestBodies[1]);
        Assert.Contains("hmm", handler.RequestBodies[1]);
    }

    [Theory]
    [InlineData(Impl.Manual)]
    [InlineData(Impl.ToolRunner)]
    public async Task RunAsync_MaxTokens_ReturnsConfigMessage(Impl impl)
    {
        var handler = new FakeAnthropicHandler().Json(MessageJson("max_tokens", Text("cut of")));
        var agent = Create(impl, handler, out _);

        var result = await agent.RunAsync("x");

        Assert.Contains("MaxTokens", result.Reply);
        Assert.Empty(result.ToolCalls);
    }

    [Theory]
    [InlineData(Impl.Manual)]
    [InlineData(Impl.ToolRunner)]
    public async Task RunAsync_ModelNeverStopsRequestingTools_StopsAtFiveIterations(Impl impl)
    {
        var handler = new FakeAnthropicHandler();
        for (var i = 0; i < 6; i++)
        {
            handler.Json(MessageJson("tool_use", ToolUse($"toolu_{i}", "find_book", """{"query":"dune"}""")));
        }

        var agent = Create(impl, handler, out _);

        var result = await agent.RunAsync("loop");

        Assert.Equal("Stopped after reaching the maximum number of tool iterations.", result.Reply);
        Assert.Equal(5, handler.RequestBodies.Count);
        Assert.Equal(5, result.ToolCalls.Count);
    }

    [Theory]
    [InlineData(Impl.Manual)]
    [InlineData(Impl.ToolRunner)]
    public async Task RunAsync_ConcatenatesMultipleTextBlocks(Impl impl)
    {
        var handler = new FakeAnthropicHandler().Json(MessageJson("end_turn", Text("Hello, "), Text("world")));
        var agent = Create(impl, handler, out _);

        var result = await agent.RunAsync("x");

        Assert.Equal("Hello, world", result.Reply);
    }

    [Theory]
    [InlineData(Impl.Manual)]
    [InlineData(Impl.ToolRunner)]
    public async Task RunAsync_CancelledToken_Throws(Impl impl)
    {
        var handler = new FakeAnthropicHandler().Json(MessageJson("end_turn", Text("x")));
        var agent = Create(impl, handler, out _);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => agent.RunAsync("x", cts.Token));
    }
}
