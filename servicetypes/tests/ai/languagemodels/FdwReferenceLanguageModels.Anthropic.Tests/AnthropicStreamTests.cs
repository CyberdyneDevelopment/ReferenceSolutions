using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic.Tests;

public sealed class AnthropicStreamTests
{
    private static readonly string[] Capabilities = ["Chat", "WebSearch"];
    private static readonly string[] Efforts = ["Medium", "High"];

    private static LanguageModelRequest Ask(IReadOnlyList<LanguageModelToolDefinition> tools)
        => new([new LanguageModelMessage(MessageRoles.ByName("User"), [new TextPart("Hi")])], tools, ReasoningEfforts.ByName("High"), 128, null, parallelToolCalls: true);

    [Fact]
    public async Task ATextAndReasoningStreamBecomesPiecesThenCompletedWithUsage()
    {
        var stream = ReplyJson.StreamStart(25)
            + ReplyJson.Event("content_block_start", """{"type":"content_block_start","index":0,"content_block":{"type":"thinking","thinking":"","signature":""}}""")
            + ReplyJson.Event("content_block_delta", """{"type":"content_block_delta","index":0,"delta":{"type":"thinking_delta","thinking":"hmm"}}""")
            + ReplyJson.Event("content_block_stop", """{"type":"content_block_stop","index":0}""")
            + ReplyJson.Event("content_block_start", """{"type":"content_block_start","index":1,"content_block":{"type":"text","text":""}}""")
            + ReplyJson.Event("content_block_delta", """{"type":"content_block_delta","index":1,"delta":{"type":"text_delta","text":"Hel"}}""")
            + ReplyJson.Event("content_block_delta", """{"type":"content_block_delta","index":1,"delta":{"type":"text_delta","text":"lo"}}""")
            + ReplyJson.Event("content_block_stop", """{"type":"content_block_stop","index":1}""")
            + ReplyJson.StreamEnd("end_turn", 15);
        var handler = new FakeAnthropicHandler().Streams(stream);
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        var events = await StreamCollector.Collect(model.Stream(Ask([]), TestContext.Current.CancellationToken));

        events.Select(e => e.Kind.Name).ShouldBe(["ReasoningPiece", "TextPiece", "TextPiece", "Completed"]);
        events.OfType<TextPieceEvent>().Select(e => e.Text).ShouldBe(["Hel", "lo"]);
        var completed = events[^1].ShouldBeOfType<CompletedEvent>();
        completed.FinishReason.Name.ShouldBe("Completed");
        completed.Usage.InputTokens.ShouldBe(25);
        completed.Usage.OutputTokens.ShouldBe(15);
    }

    [Fact]
    public async Task AToolCallStreamedInPiecesIsOneToolCallEventWithItsWholeArguments()
    {
        var stream = ReplyJson.StreamStart(5)
            + ReplyJson.Event("content_block_start", """{"type":"content_block_start","index":0,"content_block":{"type":"tool_use","id":"toolu_9","name":"lookup","input":{}}}""")
            + ReplyJson.Event("content_block_delta", """{"type":"content_block_delta","index":0,"delta":{"type":"input_json_delta","partial_json":"{\"q\":"}}""")
            + ReplyJson.Event("content_block_delta", """{"type":"content_block_delta","index":0,"delta":{"type":"input_json_delta","partial_json":"\"x\"}"}}""")
            + ReplyJson.Event("content_block_stop", """{"type":"content_block_stop","index":0}""")
            + ReplyJson.StreamEnd("tool_use", 7);
        var handler = new FakeAnthropicHandler().Streams(stream);
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        var events = await StreamCollector.Collect(model.Stream(Ask([]), TestContext.Current.CancellationToken));

        var call = events.OfType<ToolCallEvent>().ShouldHaveSingleItem().Call;
        call.CallId.ShouldBe("toolu_9");
        call.ArgumentsJson.ShouldBe("{\"q\":\"x\"}");
        events[^1].ShouldBeOfType<CompletedEvent>().FinishReason.ContinuesWithToolResults.ShouldBeTrue();
    }

    [Fact]
    public async Task AHostedWebSearchInAStreamIsHostedToolActivityEventsAndItsSourcesComeWithCompleted()
    {
        var stream = ReplyJson.StreamStart(9)
            + ReplyJson.Event("content_block_start", """{"type":"content_block_start","index":0,"content_block":{"type":"server_tool_use","id":"srvtoolu_1","name":"web_search","input":{}}}""")
            + ReplyJson.Event("content_block_delta", """{"type":"content_block_delta","index":0,"delta":{"type":"input_json_delta","partial_json":"{\"query\":\"paris\"}"}}""")
            + ReplyJson.Event("content_block_stop", """{"type":"content_block_stop","index":0}""")
            + ReplyJson.Event("content_block_start", """{"type":"content_block_start","index":1,"content_block":{"type":"web_search_tool_result","tool_use_id":"srvtoolu_1","content":[{"type":"web_search_result","title":"Paris","url":"https://example.invalid/p","encrypted_content":"x","page_age":null}]}}""")
            + ReplyJson.Event("content_block_stop", """{"type":"content_block_stop","index":1}""")
            + ReplyJson.StreamEnd("end_turn", 4);
        var handler = new FakeAnthropicHandler().Streams(stream);
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);
        var tools = new[] { LanguageModelToolDefinition.RunByProvider(HostedToolKinds.ByName("WebSearch")) };

        var events = await StreamCollector.Collect(model.Stream(Ask(tools), TestContext.Current.CancellationToken));

        events.OfType<HostedToolActivityEvent>().Count().ShouldBe(2);
        events.OfType<HostedToolActivityEvent>().First().Activity.Description.ShouldContain("paris");
        events[^1].ShouldBeOfType<CompletedEvent>().Sources.ShouldHaveSingleItem().Address.ShouldBe("https://example.invalid/p");
    }
}
