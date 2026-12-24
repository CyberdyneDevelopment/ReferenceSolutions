using System.Collections.Concurrent;
using Fdw.Results;
using Fdw.Services.Data.Abstractions;
using FdwReferenceSchedulers.Quartz.Services;
using Microsoft.Extensions.Logging;
using Quartz;
using Quartz.Impl;

namespace FdwReferenceSchedulers.Tests;

/// <summary>
/// FDW-6055: a copy of an A/B slot app that is not live fires no job, whatever its Quartz holds. The tests run a real in-memory Quartz, with the gate
/// asked on every fire, and count what reaches the job: a standby copy none, a live copy all of them, a copy that turns live only the fires after it
/// did (no burst of missed fires), and a copy that cannot read its role none, with a Warning that says so.
/// </summary>
public sealed class SlotRoleTriggerListenerTests
{
    private const int Repeats = 5;
    private const int Fires = Repeats + 1;
    private const int StandbyEventId = 26;
    private const int UnreadableEventId = 27;

    private static readonly ConcurrentDictionary<string, int> Ran = new();

    /// <summary>The job the in-memory Quartz runs: it counts that it ran, by the test it belongs to.</summary>
    public sealed class CountingJob : IJob
    {
        /// <inheritdoc />
        public Task Execute(IJobExecutionContext context)
        {
            Ran.AddOrUpdate(context.JobDetail.JobDataMap.GetString("test")!, 1, static (_, count) => count + 1);
            return Task.CompletedTask;
        }
    }

    private sealed class ScriptedRole : ISlotRole
    {
        public string? SlotName => null;

        private readonly Func<int, IGenericResult<bool>> _answer;
        private int _asked;

        public ScriptedRole(Func<int, IGenericResult<bool>> answer) => _answer = answer;

        public int Asked => _asked;

        public IGenericResult<bool> BackgroundWorkMayRun() => _answer(Interlocked.Increment(ref _asked));
    }

    private sealed class RecordingLogger : ILogger<SlotRoleTriggerListener>
    {
        private readonly ConcurrentQueue<(LogLevel Level, int EventId)> _entries = new();

        public IReadOnlyCollection<(LogLevel Level, int EventId)> Entries => _entries;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => _entries.Enqueue((logLevel, eventId.Id));
    }

    private static IGenericResult<bool> Answer(bool live)
    {
        var result = new Mock<IGenericResult<bool>>();
        result.SetupGet(r => r.IsSuccess).Returns(true);
        result.SetupGet(r => r.IsFailure).Returns(false);
        result.SetupGet(r => r.Value).Returns(live);
        return result.Object;
    }

    private static IGenericResult<bool> Unreadable()
    {
        var result = new Mock<IGenericResult<bool>>();
        result.SetupGet(r => r.IsSuccess).Returns(false);
        result.SetupGet(r => r.IsFailure).Returns(true);
        result.SetupGet(r => r.CurrentMessage).Returns("the role file cannot be read");
        return result.Object;
    }

    // Runs one trigger that fires six times, 100 ms apart, through an in-memory Quartz that has the gate on, and waits until the trigger has run out.
    private static async Task<int> Run(string test, ScriptedRole role, ILogger<SlotRoleTriggerListener> logger, CancellationToken cancellationToken)
    {
        var scheduler = await new StdSchedulerFactory(new System.Collections.Specialized.NameValueCollection
        {
            ["quartz.scheduler.instanceName"] = test,
            ["quartz.threadPool.maxConcurrency"] = "2",
        }).GetScheduler(cancellationToken);
        try
        {
            scheduler.ListenerManager.AddTriggerListener(new SlotRoleTriggerListener(role, logger));

            var job = JobBuilder.Create<CountingJob>().WithIdentity(test).UsingJobData("test", test).Build();
            var trigger = TriggerBuilder.Create().WithIdentity(test)
                .StartNow()
                .WithSimpleSchedule(s => s.WithInterval(TimeSpan.FromMilliseconds(100)).WithRepeatCount(Repeats))
                .Build();
            await scheduler.ScheduleJob(job, trigger, cancellationToken);
            await scheduler.Start(cancellationToken);

            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (await scheduler.GetTrigger(trigger.Key, cancellationToken) is not null && DateTime.UtcNow < deadline)
                await Task.Delay(50, cancellationToken);

            (await scheduler.GetTrigger(trigger.Key, cancellationToken)).ShouldBeNull("the trigger runs out its fires, vetoed or not");
        }
        finally
        {
            await scheduler.Shutdown(waitForJobsToComplete: true, cancellationToken);
        }

        return Ran.GetValueOrDefault(test);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Slots")]
    public async Task ALiveCopyRunsEveryFire()
    {
        var role = new ScriptedRole(_ => Answer(live: true));

        (await Run(nameof(ALiveCopyRunsEveryFire), role, new RecordingLogger(), TestContext.Current.CancellationToken)).ShouldBe(Fires);
        role.Asked.ShouldBe(Fires);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Slots")]
    public async Task AStandbyCopyRunsNoFireAndSaysSoOnceForEach()
    {
        var role = new ScriptedRole(_ => Answer(live: false));
        var logger = new RecordingLogger();

        (await Run(nameof(AStandbyCopyRunsNoFireAndSaysSoOnceForEach), role, logger, TestContext.Current.CancellationToken)).ShouldBe(0);
        role.Asked.ShouldBe(Fires);
        logger.Entries.Count(e => e.Level == LogLevel.Trace && e.EventId == StandbyEventId).ShouldBe(Fires);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Slots")]
    public async Task ACopyThatTurnsLiveRunsOnlyTheFiresAfterItDidWithNoBurstOfMissedOnes()
    {
        var role = new ScriptedRole(asked => Answer(live: asked > 2));

        (await Run(nameof(ACopyThatTurnsLiveRunsOnlyTheFiresAfterItDidWithNoBurstOfMissedOnes), role, new RecordingLogger(), TestContext.Current.CancellationToken))
            .ShouldBe(Fires - 2);
        role.Asked.ShouldBe(Fires);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Slots")]
    public async Task ACopyThatCannotReadItsRoleRunsNoFireAndWarnsForEachNeverCallingItStandby()
    {
        var role = new ScriptedRole(_ => Unreadable());
        var logger = new RecordingLogger();

        (await Run(nameof(ACopyThatCannotReadItsRoleRunsNoFireAndWarnsForEachNeverCallingItStandby), role, logger, TestContext.Current.CancellationToken)).ShouldBe(0);
        logger.Entries.Count(e => e.Level == LogLevel.Warning && e.EventId == UnreadableEventId).ShouldBe(Fires);
        logger.Entries.Count(e => e.EventId == StandbyEventId).ShouldBe(0);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Slots")]
    public async Task ACopyThatReadsItsRoleAgainAfterAnUnreadableAnswerRunsOnceItIsLive()
    {
        var role = new ScriptedRole(asked => asked <= 2 ? Unreadable() : Answer(live: true));

        (await Run(nameof(ACopyThatReadsItsRoleAgainAfterAnUnreadableAnswerRunsOnceItIsLive), role, new RecordingLogger(), TestContext.Current.CancellationToken))
            .ShouldBe(Fires - 2);
    }
}
