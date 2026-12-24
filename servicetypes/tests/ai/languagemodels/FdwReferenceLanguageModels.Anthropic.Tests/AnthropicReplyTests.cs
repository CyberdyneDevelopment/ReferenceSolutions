using System.Text.Json;
using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic.Tests;

public sealed class AnthropicReplyTests
{
    private static readonly string[] Capabilities = ["Chat", "Vision", "WebSearch"];
    private static readonly string[] Efforts = ["None", "Low", "Medium", "High", "ExtraHigh"];

    private static LanguageModelRequest Ask(string effort, IReadOnlyList<LanguageModelMessagePart> parts, IReadOnlyList<LanguageModelToolDefinition> tools)
        => new([new LanguageModelMessage(MessageRoles.ByName("User"), parts)], tools, ReasoningEfforts.ByName(effort), 512, "Be brief.", parallelToolCalls: true);

    private static JsonElement Sent(FakeAnthropicHandler handler) => JsonDocument.Parse(handler.RequestBodies.ShouldHaveSingleItem()).RootElement;

    [Fact]
    public async Task ATextReplyComesBackWithItsFinishReasonAndItsUsage()
    {
        var handler = new FakeAnthropicHandler().Replies(ReplyJson.Message(ReplyJson.Text("Hello there"), "end_turn", 21, 8));
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        var result = await model.Reply(Ask("Medium", [new TextPart("Hi")], []), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        var reply = result.Value.ShouldNotBeNull();
        reply.Parts.ShouldHaveSingleItem().ShouldBeOfType<TextPart>().Text.ShouldBe("Hello there");
        reply.FinishReason.Name.ShouldBe("Completed");
        reply.Usage.InputTokens.ShouldBe(21);
        reply.Usage.OutputTokens.ShouldBe(8);
    }

    [Fact]
    public async Task TheRequestCarriesTheModelIdFromTheRowTheOutputLimitAndTheSystemInstruction()
    {
        var handler = new FakeAnthropicHandler().Replies(ReplyJson.Message(ReplyJson.Text("ok"), "end_turn", 1, 1));
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        await model.Reply(Ask("Medium", [new TextPart("Hi")], []), TestContext.Current.CancellationToken);

        var sent = Sent(handler);
        sent.GetProperty("model").GetString().ShouldBe("claude-sonnet-5-5");
        sent.GetProperty("max_tokens").GetInt32().ShouldBe(512);
        sent.GetProperty("system").GetString().ShouldBe("Be brief.");
    }

    [Theory]
    [InlineData("Low", "low")]
    [InlineData("Medium", "medium")]
    [InlineData("High", "high")]
    [InlineData("ExtraHigh", "xhigh")]
    public async Task AnEffortIsSentAsAdaptiveThinkingWithTheEffortLevelAndNeverATokenBudget(string effort, string level)
    {
        var handler = new FakeAnthropicHandler().Replies(ReplyJson.Message(ReplyJson.Text("ok"), "end_turn", 1, 1));
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        await model.Reply(Ask(effort, [new TextPart("Hi")], []), TestContext.Current.CancellationToken);

        var sent = Sent(handler);
        sent.GetProperty("thinking").GetProperty("type").GetString().ShouldBe("adaptive");
        sent.GetProperty("thinking").TryGetProperty("budget_tokens", out _).ShouldBeFalse();
        sent.GetProperty("output_config").GetProperty("effort").GetString().ShouldBe(level);
    }

    [Fact]
    public async Task NoneIsSentAsThinkingDisabledWithNoEffortLevel()
    {
        var handler = new FakeAnthropicHandler().Replies(ReplyJson.Message(ReplyJson.Text("ok"), "end_turn", 1, 1));
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        await model.Reply(Ask("None", [new TextPart("Hi")], []), TestContext.Current.CancellationToken);

        var sent = Sent(handler);
        sent.GetProperty("thinking").GetProperty("type").GetString().ShouldBe("disabled");
        sent.TryGetProperty("output_config", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task ARowThatDoesNotListNoneRefusesItBeforeAnythingIsSent()
    {
        var handler = new FakeAnthropicHandler();
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, ["Low", "High"]), handler);

        var result = await model.Reply(Ask("None", [new TextPart("Hi")], []), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.Messages.Select(m => m.Code).ShouldContain("LANGUAGEMODELS-21004");
        handler.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task ThinkingBlocksBecomeTheReasoningTextAndAToolUseBecomesAToolCallPart()
    {
        var blocks = """{"type":"thinking","thinking":"let me check","signature":"sig"},{"type":"tool_use","id":"toolu_1","name":"lookup","input":{"q":"x"}}""";
        var handler = new FakeAnthropicHandler().Replies(ReplyJson.Message(blocks, "tool_use", 5, 6));
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        var result = await model.Reply(Ask("High", [new TextPart("Hi")], []), TestContext.Current.CancellationToken);

        var reply = result.Value.ShouldNotBeNull();
        reply.ReasoningText.ShouldBe("let me check");
        var call = reply.Parts.ShouldHaveSingleItem().ShouldBeOfType<ToolCallPart>();
        call.CallId.ShouldBe("toolu_1");
        call.ToolName.ShouldBe("lookup");
        JsonDocument.Parse(call.ArgumentsJson).RootElement.GetProperty("q").GetString().ShouldBe("x");
        reply.FinishReason.ContinuesWithToolResults.ShouldBeTrue();
    }

    [Theory]
    [InlineData("max_tokens", "Length")]
    [InlineData("refusal", "ContentFilter")]
    [InlineData("stop_sequence", "Completed")]
    public async Task EachStopReasonBecomesItsFinishReason(string stopReason, string finishReason)
    {
        var handler = new FakeAnthropicHandler().Replies(ReplyJson.Message(ReplyJson.Text("x"), stopReason, 1, 1));
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        var result = await model.Reply(Ask("Medium", [new TextPart("Hi")], []), TestContext.Current.CancellationToken);

        result.Value.ShouldNotBeNull().FinishReason.Name.ShouldBe(finishReason);
    }

    [Fact]
    public async Task AStopReasonWithNoFinishReasonIsACodedFailureNotAGuess()
    {
        var handler = new FakeAnthropicHandler().Replies(ReplyJson.Message(ReplyJson.Text("x"), "pause_turn", 1, 1));
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        var result = await model.Reply(Ask("Medium", [new TextPart("Hi")], []), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.Messages.Select(m => m.Code).ShouldContain("LANGUAGEMODELS-90004");
    }

    [Fact]
    public async Task AWebSearchTheProviderRunsComesBackAsActivityAndSources()
    {
        var blocks = """
            {"type":"server_tool_use","id":"srvtoolu_1","name":"web_search","input":{"query":"weather in Paris"}},
            {"type":"web_search_tool_result","tool_use_id":"srvtoolu_1","content":[{"type":"web_search_result","title":"Paris weather","url":"https://example.invalid/paris","encrypted_content":"x","page_age":null}]},
            {"type":"text","text":"It is sunny."}
            """;
        var handler = new FakeAnthropicHandler().Replies(ReplyJson.Message(blocks, "end_turn", 30, 12));
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);
        var request = Ask("Medium", [new TextPart("Weather in Paris?")], [LanguageModelToolDefinition.RunByProvider(HostedToolKinds.ByName("WebSearch"))]);

        var result = await model.Reply(request, TestContext.Current.CancellationToken);

        var sent = Sent(handler);
        sent.GetProperty("tools")[0].GetProperty("type").GetString().ShouldBe("web_search_20260209");
        var reply = result.Value.ShouldNotBeNull();
        reply.HostedToolActivities.Count.ShouldBe(2);
        reply.HostedToolActivities[0].Description.ShouldContain("weather in Paris");
        reply.Sources.ShouldHaveSingleItem().Address.ShouldBe("https://example.invalid/paris");
    }

    [Fact]
    public async Task AToolTheHostRunsIsSentWithItsInputSchema()
    {
        var handler = new FakeAnthropicHandler().Replies(ReplyJson.Message(ReplyJson.Text("ok"), "end_turn", 1, 1));
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);
        var tool = LanguageModelToolDefinition.RunByHost("lookup_city", "Finds a city", """{"type":"object","properties":{"name":{"type":"string"}},"required":["name"]}""");

        await model.Reply(Ask("Medium", [new TextPart("Hi")], [tool]), TestContext.Current.CancellationToken);

        var sentTool = Sent(handler).GetProperty("tools")[0];
        sentTool.GetProperty("name").GetString().ShouldBe("lookup_city");
        sentTool.GetProperty("input_schema").GetProperty("properties").GetProperty("name").GetProperty("type").GetString().ShouldBe("string");
        sentTool.GetProperty("input_schema").GetProperty("required")[0].GetString().ShouldBe("name");
    }

    [Fact]
    public async Task AMessageOfPartsIsSentAsTextImageDocumentToolUseAndToolResultBlocks()
    {
        var handler = new FakeAnthropicHandler().Replies(ReplyJson.Message(ReplyJson.Text("ok"), "end_turn", 1, 1));
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);
        var parts = new LanguageModelMessagePart[]
        {
            new TextPart("look"), new ImagePart("image/png", [1, 2, 3]), new FilePart("application/pdf", [4, 5]),
            new ToolCallPart("c1", "lookup", """{"q":"x"}"""), new ToolResultPart("c1", "found", false),
        };

        await model.Reply(Ask("Medium", parts, []), TestContext.Current.CancellationToken);

        var content = Sent(handler).GetProperty("messages")[0].GetProperty("content").EnumerateArray().Select(block => block.GetProperty("type").GetString()).ToList();
        content.ShouldBe(["text", "image", "document", "tool_use", "tool_result"]);
    }

    [Fact]
    public async Task AFileOfAMediaTypeTheProviderDoesNotCarryIsRefusedBeforeAnythingIsSent()
    {
        var handler = new FakeAnthropicHandler();
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        var result = await model.Reply(Ask("Medium", [new FilePart("application/zip", [1])], []), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.Messages.Select(m => m.Code).ShouldContain("ANTHROPICLM-21000");
        handler.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task AnImageToARowWithoutVisionIsRefusedBeforeAnythingIsSent()
    {
        var handler = new FakeAnthropicHandler();
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(["Chat"], Efforts), handler);

        var result = await model.Reply(Ask("Medium", [new ImagePart("image/png", [1])], []), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.Messages.Select(m => m.Code).ShouldContain("LANGUAGEMODELS-21003");
        handler.Calls.ShouldBe(0);
    }
}
