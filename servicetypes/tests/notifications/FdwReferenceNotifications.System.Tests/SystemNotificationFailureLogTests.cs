using Fdw.Abstractions;
using Fdw.Services.Messaging;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Notifications.System;
using Microsoft.Extensions.Logging;

namespace FdwReferenceNotifications.System.Tests;

/// <summary>
/// FDW-8838: a command that is not a notification request is refused with UnsupportedCommand, and the refusal writes its line when it is made,
/// so a failure that reaches a caller has a line in the journal at the default level.
/// </summary>
public sealed class SystemNotificationFailureLogTests
{
    private static SystemNotificationService Service(ILogger<SystemNotificationService> logger) =>
        new(logger, new SystemNotificationConfiguration { Name = "System" }, Mock.Of<IMessageService>());

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Logging")]
    public async Task ATypedCommandThatIsNotANotificationRequestWritesALogLineWhenItIsRefused()
    {
        var logger = new LinesLogger();

        var result = await Service(logger).Execute<INotificationResult>(Mock.Of<IGenericCommand>(), TestContext.Current.CancellationToken);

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

    private sealed class LinesLogger : ILogger<SystemNotificationService>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add($"{logLevel}: {formatter(state, exception)}");
    }
}
