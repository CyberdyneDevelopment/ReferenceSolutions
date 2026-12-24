using System.Net;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.LanguageModels.Abstractions;

namespace FdwReferenceLanguageModels.Anthropic.Tests;

/// <summary>Guard rail 2: the key comes only through the secret manager, by name, and is in no log line and no message.</summary>
public sealed class AnthropicKeyTests
{
    private static readonly string[] Capabilities = ["Chat"];
    private static readonly string[] Efforts = ["Medium"];

    private static LanguageModelRequest Ask() => new([new LanguageModelMessage(MessageRoles.ByName("User"), [new TextPart("Hi")])], [], ReasoningEfforts.ByName("Medium"), 64, null, parallelToolCalls: true);

    [Fact]
    public async Task TheKeyTheCallCarriesIsTheOneTheSecretManagerAnswered()
    {
        var handler = new FakeAnthropicHandler().Replies(ReplyJson.Message(ReplyJson.Text("ok"), "end_turn", 1, 1));
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler);

        await model.Reply(Ask(), TestContext.Current.CancellationToken);

        handler.ApiKeysSent.ShouldHaveSingleItem().ShouldBe(TestSecrets.FakeKey);
    }

    [Fact]
    public async Task TheKeyIsInNoLogLineOfASuccessfulCallOrAFailedOne()
    {
        var logs = new CapturedLogs();
        var handler = new FakeAnthropicHandler()
            .Replies(ReplyJson.Message(ReplyJson.Text("ok"), "end_turn", 1, 1))
            .Fails(HttpStatusCode.InternalServerError, "api_error");
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler, loggers: logs.Factory());

        await model.Reply(Ask(), TestContext.Current.CancellationToken);
        var failed = await model.Reply(Ask(), TestContext.Current.CancellationToken);

        logs.Lines.ShouldNotBeEmpty();
        logs.Lines.ShouldAllBe(line => !line.Contains(TestSecrets.FakeKey, StringComparison.Ordinal));
        failed.Messages.ShouldAllBe(message => !message.Message.Contains(TestSecrets.FakeKey, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ASecretFailureStatesTheSecretsNameAndNotItsValue()
    {
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), new FakeAnthropicHandler(), secretExists: false);

        var result = await model.Reply(Ask(), TestContext.Current.CancellationToken);

        // A failed secret read is passed up under the model's message (FDW-8538): the read's own failure first, the model's message last. The model's message
        // states the secret's name; no message the failure carries states its value.
        result.IsFailure.ShouldBeTrue();
        result.Messages[^1].Message.ShouldContain(TestSecrets.SecretName, Case.Sensitive);
        result.Messages.ShouldAllBe(message => !message.Message.Contains(TestSecrets.FakeKey, StringComparison.Ordinal));
    }

    [Fact]
    public void BuildingTheModelReadsNoSecretSoAHostStartsWithTheRowPresentAndTheKeyAbsent()
    {
        var secrets = new Mock<ISecretManagerProvider>(MockBehavior.Strict);
        var factory = new AnthropicLanguageModelFactory(secrets.Object, new AuthenticationContextAccessor(), new FakeAnthropicHandler().Client, null);

        var created = factory.Create(AnthropicTestKit.Row(Capabilities, Efforts));

        created.IsSuccess.ShouldBeTrue();
        secrets.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ARowWhoseKeyIsAbsentRefusesTheCallWithTheSecretsNameAndMakesNoOutsideCall()
    {
        var handler = new FakeAnthropicHandler();
        var model = AnthropicTestKit.Model(AnthropicTestKit.Row(Capabilities, Efforts), handler, secretExists: false);

        var reply = await model.Reply(Ask(), TestContext.Current.CancellationToken);
        var stream = await StreamCollector.Collect(model.Stream(Ask(), TestContext.Current.CancellationToken));

        reply.Messages.Select(m => m.Code).ShouldContain("LANGUAGEMODELS-30000");
        stream.ShouldHaveSingleItem().ShouldBeOfType<FailedEvent>().Failure.Messages.Select(m => m.Code).ShouldContain("LANGUAGEMODELS-30000");
        handler.Calls.ShouldBe(0);
    }
}
