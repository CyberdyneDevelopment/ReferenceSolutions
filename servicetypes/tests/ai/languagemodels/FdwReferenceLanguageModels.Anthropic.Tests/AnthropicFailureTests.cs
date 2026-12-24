using System.Net;
using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic.Tests;

/// <summary>Acceptance criterion 9 against the Anthropic transport: each failure the API answers with is its own coded message, found by the SDK's typed exception.</summary>
public sealed class AnthropicFailureTests
{
    private static readonly string[] Capabilities = ["Chat"];
    private static readonly string[] Efforts = ["Medium"];

    private static LanguageModelRequest Ask() => new([new LanguageModelMessage(MessageRoles.ByName("User"), [new TextPart("Hi")])], [], ReasoningEfforts.ByName("Medium"), 64, null, parallelToolCalls: true);

    [Theory]
    [InlineData(429, "rate_limit_error", "LANGUAGEMODELS-80001")]
    [InlineData(413, "request_too_large", "LANGUAGEMODELS-21000")]
    [InlineData(400, "invalid_request_error", "LANGUAGEMODELS-21002")]
    [InlineData(500, "api_error", "LANGUAGEMODELS-70000")]
    [InlineData(529, "overloaded_error", "LANGUAGEMODELS-70000")]
    public async Task AnErrorAnswerBecomesItsCodedFailure(int status, string errorType, string code)
    {
        var handler = new FakeAnthropicHandler().Fails((HttpStatusCode)status, errorType);
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        var result = await model.Reply(Ask(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.Messages.Select(m => m.Code).ShouldContain(code);
    }

    [Fact]
    public async Task AnErrorAnswerToAStreamIsAStreamOfOneFailedEvent()
    {
        var handler = new FakeAnthropicHandler().Fails(HttpStatusCode.TooManyRequests, "rate_limit_error");
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        var events = await StreamCollector.Collect(model.Stream(Ask(), TestContext.Current.CancellationToken));

        events.ShouldHaveSingleItem().ShouldBeOfType<FailedEvent>().Failure.Messages.Select(m => m.Code).ShouldContain("LANGUAGEMODELS-80001");
    }

    [Fact]
    public async Task ASecretThatIsNotFoundIsACodedFailureAndNothingIsSent()
    {
        var handler = new FakeAnthropicHandler();
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler, secretExists: false);

        var result = await model.Reply(Ask(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.Messages.Select(m => m.Code).ShouldContain("LANGUAGEMODELS-30000");
        handler.Calls.ShouldBe(0);
    }
}
