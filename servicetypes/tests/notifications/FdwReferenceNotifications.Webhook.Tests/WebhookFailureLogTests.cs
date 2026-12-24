using System.Net;
using Fdw.Abstractions;
using Fdw.Results;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.SecretManagers.Abstractions;
using Microsoft.Extensions.Logging;
using Moq.Protected;

namespace FdwReferenceNotifications.Webhook.Tests;

/// <summary>
/// FDW-8838: a webhook whose receiver answers with a failure status writes a Warning line with the status and the receiver's body, and a send
/// that fails or a command that is not a notification request writes a line when the failure is made, so a failure that reaches a screen has
/// a line in the journal at the default level (the status used to be logged at Debug only).
/// </summary>
public sealed class WebhookFailureLogTests
{
    [Fact]
    public async Task AReceiverThatAnswers500WritesAWarningWithTheStatusAndBody()
    {
        var logger = new LinesLogger();
        var service = Service(logger, HttpStatusCode.InternalServerError, "receiver is down");

        var sent = await service.Send(Request(), TestContext.Current.CancellationToken);

        sent.IsSuccess.ShouldBeTrue();
        sent.Value!.IsSuccess.ShouldBeFalse();
        var warning = logger.Lines.Where(line => line.StartsWith("Warning", StringComparison.Ordinal)).ShouldHaveSingleItem();
        warning.ShouldContain("500");
        warning.ShouldContain("receiver is down");
    }

    [Fact]
    public async Task AReceiverThatAnswers200WritesNoWarning()
    {
        var logger = new LinesLogger();
        var service = Service(logger, HttpStatusCode.OK, "{}");

        var sent = await service.Send(Request(), TestContext.Current.CancellationToken);

        sent.Value!.IsSuccess.ShouldBeTrue();
        logger.Lines.ShouldNotContain(line => line.StartsWith("Warning", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ACommandThatIsNotANotificationRequestWritesALogLineWhenItIsRefused()
    {
        var logger = new LinesLogger();
        var service = Service(logger, HttpStatusCode.OK, "{}");

        var executed = await service.Execute(Mock.Of<IGenericCommand>(), TestContext.Current.CancellationToken);

        executed.IsFailure.ShouldBeTrue();
        logger.Lines.ShouldNotBeEmpty();
    }

    private static NotificationRequest Request() =>
        new(
            channelName: "Webhook",
            recipients: new[] { "https://hooks.example.com" },
            subject: "Test Subject",
            message: "Test message",
            priority: NotificationPriorities.Normal);

    private static WebhookNotificationService Service(ILogger<WebhookNotificationService> logger, HttpStatusCode answer, string body)
    {
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(answer) { Content = new StringContent(body) });
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(new HttpClient(handler.Object));
        var configuration = new WebhookNotificationConfiguration
        {
            Url = "https://hooks.example.com/notify",
            Method = "POST",
            ContentType = "application/json",
            TimeoutSeconds = 30,
            RetryCount = 0,
        };
        return new WebhookNotificationService(logger, factory.Object, Mock.Of<ISecretManagerProvider>(), new AuthenticationContextAccessor(), configuration);
    }

    private sealed class LinesLogger : ILogger<WebhookNotificationService>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add($"{logLevel}: {formatter(state, exception)}");
    }
}
