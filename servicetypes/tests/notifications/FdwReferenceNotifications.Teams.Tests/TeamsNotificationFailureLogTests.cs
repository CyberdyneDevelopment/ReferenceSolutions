using System.Net;
using Fdw.Abstractions;
using Fdw.Services.Notifications.Abstractions;
using Microsoft.Extensions.Logging;

namespace FdwReferenceNotifications.Teams.Tests;

/// <summary>
/// FDW-8838: the Teams service takes notifications only through Send, so its Execute overloads refuse every command, a notification request with
/// UseSendMethod and any other command with UnsupportedCommand. Each refusal writes its line when it is made, so a failure that reaches a caller
/// has a line in the journal at the default level.
/// </summary>
public sealed class TeamsNotificationFailureLogTests
{
    private static IGenericService Service(ILogger<TeamsNotificationService> logger)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient("TeamsNotifications")).Returns(new HttpClient(new MockHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK))));
        return new TeamsNotificationService(logger, factory.Object, new TeamsNotificationConfiguration { DefaultWebhookUrl = "https://example.com/webhook" }, new AllowEveryAddress());
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Logging")]
    public async Task ATypedCommandThatIsNotANotificationRequestWritesALogLineWhenItIsRefused()
    {
        var logger = new LinesLogger();

        var result = await Service(logger).Execute<int>(Mock.Of<IGenericCommand>(), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Code!.Name.ShouldBe("UnsupportedCommand");
        logger.Lines.ShouldNotBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Logging")]
    public async Task ACommandThatIsNotANotificationRequestWritesALogLineWhenItIsRefused()
    {
        var logger = new LinesLogger();

        var result = await Service(logger).Execute(Mock.Of<IGenericCommand>(), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Code!.Name.ShouldBe("UnsupportedCommand");
        logger.Lines.ShouldNotBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Logging")]
    public async Task ANotificationRequestSentThroughExecuteWritesALogLineWhenItIsRefusedWithUseSendMethod()
    {
        var logger = new LinesLogger();
        var request = NotificationRequest.Create("Teams").WithSubject("Pipeline failed").WithMessage("Pipeline XYZ failed").To(new[] { "https://example.com/webhook" }).Build();

        var result = await Service(logger).Execute(request, TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Code!.Name.ShouldBe("UseSendMethod");
        logger.Lines.ShouldNotBeEmpty();
    }

    private sealed class LinesLogger : ILogger<TeamsNotificationService>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add($"{logLevel}: {formatter(state, exception)}");
    }
}
