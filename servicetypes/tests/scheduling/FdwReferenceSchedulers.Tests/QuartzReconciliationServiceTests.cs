using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using FdwReferenceSchedulers.Quartz;
using FdwReferenceSchedulers.Quartz.Logging;
using FdwReferenceSchedulers.Quartz.Services;
using FdwReferenceSchedulers.Tests.Scenarios;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSchedulers.Tests;

/// <summary>
/// FDW-7285: a reconciliation pass whose load fails is a failed pass. Each of the four reads it depends on answers its cause as the pass's result, the loop logs that cause's code at Error,
/// and no completed-pass line follows it; a pass that succeeds logs the completed line as before. Run through the loop itself, because the loop is what reads the result and logs.
/// </summary>
public sealed class QuartzReconciliationServiceTests
{
    private const int NotCompletedEventId = 549;
    private const int CompletedEventId = 543;
    private const int NativeCallFailedEventId = 90001;

    private sealed class Harness
    {
        public Mock<IScheduleConfigurationProvider> Schedules { get; } = new();

        public Mock<IDomainConfigurationProvider<ISchedulerImplementationConfiguration>> SchedulerRows { get; } = new();

        public Mock<IQuartzSchedulingFactory> Factory { get; } = new();

        public Mock<IFrameworkSchedulingService> Service { get; } = new();

        public CapturingLogger Logger { get; } = new();

        public Harness()
        {
            var role = new Mock<ISlotRole>();
            role.Setup(r => r.BackgroundWorkMayRun()).Returns(GenericResult<bool>.Success(true));
            Role = role.Object;

            SchedulerRows
                .Setup(r => r.Get(It.IsAny<CancellationToken>()))
                .ReturnsAsync(GenericResult<IReadOnlyList<ISchedulerImplementationConfiguration>>.Success([new Mock<ISchedulerImplementationConfiguration>().Object]));
            // Reconciliation states WithoutFilledMembers now (FDW-10803); answer that GetAll overload with the no-argument setup above.
            SchedulerRows
                .Setup(r => r.Get(It.IsAny<int>(), It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
                .Returns((int level, ConfigurationReadOptions options, CancellationToken ct) => SchedulerRows.Object.Get(ct));
            Factory
                .Setup(f => f.Create(It.IsAny<IGenericConfiguration>()))
                .Returns(GenericResult<IFrameworkSchedulingService>.Success(Service.Object));
            Schedules
                .Setup(s => s.Get(ConfigurationLevels.WholeAggregate, It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()))
                .ReturnsAsync(GenericResult<IReadOnlyList<IScheduleImplementationConfiguration>>.Success([]));
            Service
                .Setup(s => s.GetSchedules(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(GenericResult<IReadOnlyCollection<IGenericSchedule>>.Success([]));
        }

        private ISlotRole Role { get; }

        // Why the loop is started and stopped: a pass is the loop's own step, and the loop reads the pass's result; the interval is long, so exactly one pass runs before the stop.
        public async Task<IReadOnlyList<(EventId EventId, LogLevel Level, string Text)>> RunOnePass()
        {
            var service = new QuartzReconciliationService(
                Schedules.Object, SchedulerRows.Object, Factory.Object, new FireItems().Owed(Schedules.Object, new Mock<global::Quartz.IScheduler>().Object), FireItems.NoneHeldByName(), new AuthenticationContextAccessor(), Role, TimeSpan.FromHours(1), new LoggerOf<QuartzReconciliationService>(Logger));

            await service.StartAsync(TestContext.Current.CancellationToken);
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (!Logger.Entries.Any(entry => entry.EventId.Id is NotCompletedEventId or CompletedEventId) && DateTime.UtcNow < deadline)
            {
                await Task.Delay(5, TestContext.Current.CancellationToken);
            }

            await service.StopAsync(TestContext.Current.CancellationToken);
            return Logger.Entries;
        }
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Scheduling")]
    public async Task AScheduleLoadThatFailsLogsItsCauseCodeAndNoCompletedPass()
    {
        var harness = new Harness();
        var cause = QuartzSchedulingLog.TriggerDataMissing(NullLogger.Instance, "Nightly", "Cron", "CronExpression");
        harness.Schedules
            .Setup(s => s.Get(ConfigurationLevels.WholeAggregate, It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<IScheduleImplementationConfiguration>>.Failure(cause));

        var entries = await harness.RunOnePass();

        entries.Where(entry => entry.EventId.Id == NotCompletedEventId).ShouldHaveSingleItem()
            .ShouldSatisfyAllConditions(
                entry => entry.Level.ShouldBe(LogLevel.Error),
                entry => entry.Text.ShouldContain(cause.Code!));
        entries.ShouldNotContain(entry => entry.EventId.Id == CompletedEventId);
        entries.ShouldNotContain(entry => entry.EventId.Id == NativeCallFailedEventId);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Scheduling")]
    public async Task ASchedulerConfigurationReadThatAnswersNoRowIsAFailedPassWithItsOwnCode()
    {
        var harness = new Harness();
        harness.SchedulerRows
            .Setup(r => r.Get(It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<ISchedulerImplementationConfiguration>>.Success([]));

        var entries = await harness.RunOnePass();

        entries.Where(entry => entry.EventId.Id == NotCompletedEventId).ShouldHaveSingleItem()
            .Text.ShouldContain(QuartzSchedulingLog.NoSchedulerConfiguration(NullLogger.Instance).Code!);
        entries.ShouldNotContain(entry => entry.EventId.Id == CompletedEventId);
        entries.ShouldNotContain(entry => entry.EventId.Id == NativeCallFailedEventId);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Scheduling")]
    public async Task AFailedLiveReadIsAFailedPassWithItsCauseCode()
    {
        var harness = new Harness();
        var cause = QuartzSchedulingLog.TriggerDataMissing(NullLogger.Instance, "Nightly", "Cron", "CronExpression");
        harness.Service
            .Setup(s => s.GetSchedules(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyCollection<IGenericSchedule>>.Failure(cause));

        var entries = await harness.RunOnePass();

        entries.Where(entry => entry.EventId.Id == NotCompletedEventId).ShouldHaveSingleItem().Text.ShouldContain(cause.Code!);
        entries.ShouldNotContain(entry => entry.EventId.Id == CompletedEventId);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Scheduling")]
    public async Task APassThatLoadsEverythingLogsItsCompletedLineAndNoFailure()
    {
        var harness = new Harness();

        var entries = await harness.RunOnePass();

        entries.ShouldContain(entry => entry.EventId.Id == CompletedEventId);
        entries.ShouldNotContain(entry => entry.EventId.Id == NotCompletedEventId);
        entries.ShouldNotContain(entry => entry.EventId.Id == NativeCallFailedEventId);
    }

    private sealed class LoggerOf<T>(ILogger inner) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => inner.BeginScope(state);

        public bool IsEnabled(LogLevel logLevel) => inner.IsEnabled(logLevel);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => inner.Log(logLevel, eventId, state, exception, formatter);
    }

    private sealed class CapturingLogger : ILogger
    {
        private readonly object _gate = new();
        private readonly List<(EventId EventId, LogLevel Level, string Text)> _entries = [];

        public IReadOnlyList<(EventId EventId, LogLevel Level, string Text)> Entries
        {
            get
            {
                lock (_gate)
                {
                    return [.. _entries];
                }
            }
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (_gate)
            {
                _entries.Add((eventId, logLevel, formatter(state, exception)));
            }
        }
    }
}
