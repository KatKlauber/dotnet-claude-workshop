using BookTracker.Api.Services;
using static BookTracker.Tests.AgentTestSupport;

namespace BookTracker.Tests;

public class StreamingServiceTests
{
    private static string StartEvent => Sse("message_start",
        """{"type":"message_start","message":{"id":"msg_1","type":"message","role":"assistant","model":"test-model","content":[],"stop_reason":null,"stop_sequence":null,"usage":{"input_tokens":1,"output_tokens":1}}}""");

    private static string BlockStart => Sse("content_block_start",
        """{"type":"content_block_start","index":0,"content_block":{"type":"text","text":""}}""");

    private static string BlockStop => Sse("content_block_stop", """{"type":"content_block_stop","index":0}""");

    private static string MessageDelta => Sse("message_delta",
        """{"type":"message_delta","delta":{"stop_reason":"end_turn","stop_sequence":null},"usage":{"output_tokens":5}}""");

    private static string MessageStop => Sse("message_stop", """{"type":"message_stop"}""");

    private static async Task<List<string>> Collect(IAsyncEnumerable<string> stream)
    {
        var chunks = new List<string>();
        await foreach (var c in stream)
        {
            chunks.Add(c);
        }

        return chunks;
    }

    [Fact]
    public async Task StreamAsync_YieldsOnlyTextDeltas_InOrder()
    {
        var handler = new FakeAnthropicHandler().EventStream(
            StartEvent + BlockStart + TextDeltaSse("Hel") + TextDeltaSse("lo") + TextDeltaSse(" world")
            + BlockStop + MessageDelta + MessageStop);
        var service = new StreamingService(CreateClient(handler), Options());

        var chunks = await Collect(service.StreamAsync("hi"));

        Assert.Equal(["Hel", "lo", " world"], chunks);
    }

    [Fact]
    public async Task StreamAsync_IgnoresNonTextDeltas()
    {
        var inputJsonDelta = Sse("content_block_delta",
            """{"type":"content_block_delta","index":0,"delta":{"type":"input_json_delta","partial_json":"{}"}}""");
        var handler = new FakeAnthropicHandler().EventStream(
            StartEvent + BlockStart + inputJsonDelta + TextDeltaSse("only") + BlockStop + MessageDelta + MessageStop);
        var service = new StreamingService(CreateClient(handler), Options());

        var chunks = await Collect(service.StreamAsync("hi"));

        Assert.Equal(["only"], chunks);
    }

    [Fact]
    public async Task StreamAsync_WithNoDeltas_YieldsNothing()
    {
        var handler = new FakeAnthropicHandler().EventStream(StartEvent + MessageDelta + MessageStop);
        var service = new StreamingService(CreateClient(handler), Options());

        Assert.Empty(await Collect(service.StreamAsync("hi")));
    }

    [Fact]
    public async Task StreamAsync_SendsStreamingRequestWithPromptModelAndSystem()
    {
        var handler = new FakeAnthropicHandler().EventStream(StartEvent + MessageStop);
        var service = new StreamingService(CreateClient(handler), Options());

        await Collect(service.StreamAsync("tell me a story"));

        var body = Assert.Single(handler.RequestBodies);
        Assert.Contains("\"stream\":true", body.Replace(" ", ""));
        Assert.Contains("tell me a story", body);
        Assert.Contains("test-model", body);
        Assert.Contains("test system prompt", body);
    }

    [Fact]
    public async Task StreamAsync_CancelledToken_Throws()
    {
        var handler = new FakeAnthropicHandler().EventStream(StartEvent + TextDeltaSse("x") + MessageStop);
        var service = new StreamingService(CreateClient(handler), Options());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Collect(service.StreamAsync("hi", cts.Token)));
    }
}
