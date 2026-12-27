using System.Globalization;
using Fdw.Configuration;
using Fdw.Messages;
using Fdw.Operations.Abstractions.Evaluations;
using Fdw.Operations.Abstractions.Policies;
using Fdw.Operations.Abstractions.TypeCollections.ExecutionStateOptions;
using Fdw.Results;
using Fdw.Results.Abstractions;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Execution.Abstractions;
using Fdw.Services.Execution.Abstractions.OptionTypes;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using FdwReferenceSchedulers.Quartz;
using FdwReferenceSchedulers.Quartz.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;
using Reqnroll;
using ProcessStateKinds = Fdw.Services.Execution.Abstractions.OptionTypes.States;

namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>The steps of OwedFires.feature (FDW-10397).</summary>
[Binding]
internal sealed class OwedFireSteps
{
    private const string Nightly = "Nightly";

    private static readonly Guid ScheduleId = Guid.Parse("01a1be2a-1039-7000-8000-000000000001");

    // The newest 02:00 that has passed.
    private static readonly DateTimeOffset Due = new(DateTime.UtcNow.AddHours(-2).Date.AddHours(2), TimeSpan.Zero);

    private readonly FireItems _items = new();
    private readonly Mock<IScheduleImplementationConfiguration> _schedule = new();
    private readonly Mock<IScheduleConfigurationProvider> _schedules = new();
    private readonly Mock<IScheduler> _quartz = new();
    private readonly Mock<IGenericScheduledExecutionHandler> _etl = new();
    private readonly Mock<IScheduleFireRecorder> _recorder = new();
    private readonly Mock<IFrameworkSchedulingService> _service = new();
    private readonly List<(DateTime Due, Guid? Item)> _calls = [];
    private readonly List<(IJobDetail Job, ITrigger Trigger)> _sentAgain = [];
    private IReadOnlyList<IScheduleImplementationConfiguration> _configured;
    private Func<IGenericResult<IProcessResult>> _answer = Accepted;
    private bool _stopsBeforeItRecords;

    public OwedFireSteps()
    {
        _schedule.SetupGet(s => s.Id).Returns(ScheduleId);
        _schedule.SetupGet(s => s.Name).Returns(Nightly);
        _schedule.SetupGet(s => s.IsEnabled).Returns(true);
        _schedule.SetupGet(s => s.TenantId).Returns(Guid.Parse("92420000-0000-0000-0000-00000000000a"));
        _schedule.SetupGet(s => s.ScheduleType).Returns("Cron");
        _schedule.SetupGet(s => s.CronExpression).Returns("0 0 2 * * ?");
        _schedule.SetupGet(s => s.TimeZoneId).Returns("UTC");
        _configured = [_schedule.Object];
        _schedules.Setup(s => s.Get(ScheduleId, ConfigurationLevels.WholeAggregate, It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IScheduleImplementationConfiguration>.Success(_schedule.Object));
        _schedules.Setup(s => s.Get(ConfigurationLevels.WholeAggregate, It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => GenericResult<IReadOnlyList<IScheduleImplementationConfiguration>>.Success(_configured));
        _quartz.Setup(q => q.GetCurrentlyExecutingJobs(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _quartz.Setup(q => q.ScheduleJob(It.IsAny<IJobDetail>(), It.IsAny<ITrigger>(), It.IsAny<CancellationToken>()))
            .Callback((IJobDetail job, ITrigger trigger, CancellationToken _) => _sentAgain.Add((job, trigger)))
            .ReturnsAsync(DateTimeOffset.UtcNow);
        _etl.Setup(e => e.ExecuteScheduledProcess(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<Guid?>(), It.IsAny<IReadOnlyDictionary<string, object>?>(),
                It.IsAny<CancellationToken>()))
            .Returns((string _, string _, DateTime due, DateTime _, Guid? item, IReadOnlyDictionary<string, object>? _, CancellationToken _) =>
            {
                _calls.Add((due, item));
                return Task.FromResult(_answer());
            });
        _recorder.Setup(r => r.Opened(It.IsAny<ScheduleFire>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScheduleFire fire, CancellationToken _) => GenericResult<Guid?>.Success(_items.Open(fire.ScheduleId, new DateTimeOffset(fire.ScheduledFireTime, TimeSpan.Zero))));
        _recorder.Setup(r => r.Closed(It.IsAny<ScheduleFire>(), It.IsAny<Guid?>(), It.IsAny<IProcessState>(), It.IsAny<IGenericResult?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ScheduleFire _, Guid? item, IProcessState outcome, IGenericResult? _, CancellationToken _) =>
            {
                if (_stopsBeforeItRecords)
                    throw new InvalidOperationException("The scheduler stopped");

                return item is { } id ? _items.Move(id, outcome.ClosesWith) : GenericResult.Success();
            });
        _service.Setup(s => s.GetSchedules(It.IsAny<bool>(), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<IReadOnlyCollection<IGenericSchedule>>.Success([]));
        _service.Setup(s => s.CreateSchedule(It.IsAny<IGenericSchedule>(), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult.Success());
        _service.Setup(s => s.TriggerCatchup(It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult.Success());
    }

    [Given("the nightly schedule states {int} retries, {int} seconds apart")]
    public void TheScheduleStatesRetries(int retries, int seconds)
    {
        _schedule.SetupGet(s => s.MaxRetries).Returns(retries);
        _schedule.SetupGet(s => s.RetryDelaySeconds).Returns(seconds);
    }

    [Given("the scheduler stops while it sends a fire")]
    public void TheSchedulerStopsWhileItSends() => _answer = () => throw new InvalidOperationException("The scheduler stopped");

    [Given("the scheduler stops after a fire's run is accepted")]
    public void TheSchedulerStopsAfterTheRunIsAccepted() => _stopsBeforeItRecords = true;

    [Given("the ETL host is busy")]
    public void TheEtlHostIsBusy() => _answer = () => Refused(retryable: true);

    [Given("the ETL host refuses the fire")]
    public void TheEtlHostRefuses() => _answer = () => Refused(retryable: false);

    [Given("the nightly schedule is a {string} schedule whose last run time was not written")]
    public void TheScheduleIsOfKind(string kind)
    {
        _schedule.SetupGet(s => s.ScheduleType).Returns(kind);
        _schedule.SetupGet(s => s.OneTimeDateTime).Returns(Due);
        _schedule.SetupGet(s => s.MissedFireRule).Returns("FireOnce");
        _schedule.SetupGet(s => s.LastRunTime).Returns(string.Equals(kind, "Cron", StringComparison.Ordinal) ? Due.AddDays(-1) : (DateTimeOffset?)null);
    }

    [Given("its newest fire was recorded as {string}")]
    public void ItsNewestFireWasRecorded(string state) => _items.Move(_items.Open(ScheduleId, Due), ExecutionStateTypes.ByName(state));

    [When("the nightly fire comes due")]
    public async Task TheFireComesDue()
    {
        var job = JobBuilder.Create<ScheduledPipelineJob>().WithIdentity(ScheduleId.ToString("D"), "Schedules")
            .UsingJobData(ScheduledPipelineJob.ProcessIdKey, Guid.Empty.ToString("D"))
            .UsingJobData(ScheduledPipelineJob.ScheduleIdKey, ScheduleId.ToString("D"))
            .UsingJobData(ScheduledPipelineJob.DataStoreNameKey, "Main")
            .UsingJobData(ScheduledPipelineJob.PathNameKey, "sched")
            .UsingJobData(ScheduledPipelineJob.ScheduleContainerNameKey, "Schedule")
            .Build();
        _ = await Record.ExceptionAsync(() => Run(job, null));
    }

    [When("the scheduler starts again")]
    public async Task TheSchedulerStartsAgain()
    {
        _sentAgain.Clear();
        var scheduler = new Mock<ISchedulerImplementationConfiguration>();
        scheduler.SetupGet(s => s.DataStoreName).Returns("Main");
        scheduler.SetupGet(s => s.PathName).Returns("sched");
        scheduler.SetupGet(s => s.ScheduleContainerName).Returns("Schedule");
        var sent = await _items.Owed(_schedules.Object, _quartz.Object).SendAgain(_configured, scheduler.Object, TestContext.Current.CancellationToken);
        sent.IsSuccess.ShouldBeTrue(sent.CurrentMessage);
    }

    [When("the scheduler starts again and sends the fire")]
    public async Task TheSchedulerStartsAgainAndSends()
    {
        await TheSchedulerStartsAgain();
        await RunTheFireSentAgain();
    }

    [When("a pass runs while the fire is being sent")]
    public Task APassRunsWhileItIsSent()
    {
        var firing = new Mock<IJobExecutionContext>();
        firing.SetupGet(c => c.MergedJobDataMap).Returns(new JobDataMap { [ScheduledPipelineJob.ScheduleIdKey] = ScheduleId.ToString("D") });
        _quartz.Setup(q => q.GetCurrentlyExecutingJobs(It.IsAny<CancellationToken>())).ReturnsAsync([firing.Object]);
        return TheSchedulerStartsAgain();
    }

    [When("a pass runs while Quartz holds the retry")]
    public Task APassRunsWhileQuartzHoldsTheRetry()
    {
        var held = _quartz.Invocations.SelectMany(call => call.Arguments).OfType<ITrigger>().ShouldHaveSingleItem().Key;
        _quartz.Setup(q => q.CheckExists(held, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        return TheSchedulerStartsAgain();
    }

    [When("the fire ends before Quartz runs it")]
    public async Task TheFireEndsBeforeQuartzRunsIt()
    {
        var sent = _sentAgain.ShouldHaveSingleItem();
        _items.Move(Guid.Parse(sent.Trigger.JobDataMap.GetString(ScheduledPipelineJob.FireItemKey).ShouldNotBeNull()), ExecutionStateTypes.Completed);
        await Run(sent.Job, sent.Trigger);
    }

    [When("the nightly schedule is disabled")]
    public void TheScheduleIsDisabled() => _schedule.SetupGet(s => s.IsEnabled).Returns(false);

    [When("the nightly schedule is deleted")]
    public void TheScheduleIsDeleted()
    {
        _configured = [];
        var gone = new Mock<IGenericResult<IScheduleImplementationConfiguration>>();
        gone.SetupGet(r => r.IsSuccess).Returns(true);
        _schedules.Setup(s => s.Get(ScheduleId, ConfigurationLevels.WholeAggregate, It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(gone.Object);
    }

    [When("the nightly schedule is unreadable")]
    public void TheScheduleIsUnreadable()
    {
        _configured = [];
        _schedules.Setup(s => s.Get(ScheduleId, ConfigurationLevels.WholeAggregate, It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IScheduleImplementationConfiguration>.Failure(new GenericMessage("The schedule row could not be read")));
    }

    [When("the scheduler creates its triggers")]
    public async Task TheSchedulerCreatesItsTriggers()
    {
        var rows = new Mock<IDomainConfigurationProvider<ISchedulerImplementationConfiguration>>();
        rows.Setup(r => r.Get(It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<ISchedulerImplementationConfiguration>>.Success([new Mock<ISchedulerImplementationConfiguration>().Object]));
        // Reconciliation states WithoutFilledMembers now (FDW-10803); answer that GetAll overload with the no-argument setup above.
        rows.Setup(r => r.Get(It.IsAny<int>(), It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .Returns((int level, ConfigurationReadOptions options, CancellationToken ct) => rows.Object.Get(ct));
        var factory = new Mock<IQuartzSchedulingFactory>();
        factory.Setup(f => f.Create(It.IsAny<IGenericConfiguration>())).Returns(GenericResult<IFrameworkSchedulingService>.Success(_service.Object));
        var role = new Mock<ISlotRole>();
        role.Setup(r => r.BackgroundWorkMayRun()).Returns(GenericResult<bool>.Success(true));
        var logged = new PassLogger();
        using var pass = new QuartzReconciliationService(
            _schedules.Object, rows.Object, factory.Object, _items.Owed(_schedules.Object, _quartz.Object), FireItems.NoneHeldByName(), new AuthenticationContextAccessor(), role.Object,
            TimeSpan.FromHours(1), logged);

        // The interval is long, so one pass runs before the stop.
        await pass.StartAsync(TestContext.Current.CancellationToken);
        (await logged.Completed.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).ShouldBeTrue("the pass did not complete");
        await pass.StopAsync(TestContext.Current.CancellationToken);
    }

    [Then("the fire is sent again now, as attempt {int}")]
    public void TheFireIsSentAgainNow(int attempt)
    {
        var trigger = _sentAgain.ShouldHaveSingleItem().Trigger;
        trigger.StartTimeUtc.ShouldBe(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(10));
        trigger.JobDataMap.GetString(ScheduledPipelineJob.RetryAttemptKey).ShouldBe(attempt.ToString(CultureInfo.InvariantCulture));
    }

    [Then("the fire is sent again {int} seconds after the failure, as attempt {int}")]
    public void TheFireIsSentAgainAfter(int seconds, int attempt)
    {
        var trigger = _sentAgain.ShouldHaveSingleItem().Trigger;
        trigger.StartTimeUtc.ShouldBe(DateTimeOffset.UtcNow.AddSeconds(seconds), TimeSpan.FromSeconds(10));
        trigger.JobDataMap.GetString(ScheduledPipelineJob.RetryAttemptKey).ShouldBe(attempt.ToString(CultureInfo.InvariantCulture));
    }

    [Then("its run is accepted for the same due time under the same item")]
    public async Task ItsRunIsAccepted()
    {
        _answer = Accepted;
        _stopsBeforeItRecords = false;
        await RunTheFireSentAgain();
        _calls.Count.ShouldBe(2);
        _calls[1].ShouldBe(_calls[0]);
        _calls[1].Due.ShouldBe(Due.UtcDateTime);
    }

    [Then("the fire's item is {string}")]
    public void TheFiresItemIs(string state) => _items.States.ShouldBe([state]);

    [Then("nothing is sent again")]
    public void NothingIsSentAgain() => _sentAgain.ShouldBeEmpty();

    [Then("the ETL host was called once")]
    public void TheEtlHostWasCalledOnce() => _calls.ShouldHaveSingleItem();

    [Then("the nightly trigger is not created")]
    public void TheTriggerIsNotCreated() => _service.Verify(s => s.CreateSchedule(It.IsAny<IGenericSchedule>(), It.IsAny<CancellationToken>()), Times.Never);

    [Then("the nightly trigger is created")]
    public void TheTriggerIsCreated() => _service.Verify(s => s.CreateSchedule(It.IsAny<IGenericSchedule>(), It.IsAny<CancellationToken>()), Times.Once);

    [Then("no missed fire of it is caught up")]
    public void NoMissedFireIsCaughtUp()
    {
        TheTriggerIsCreated();
        _service.Verify(s => s.TriggerCatchup(It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static IGenericResult<IProcessResult> Accepted()
    {
        var run = new Mock<IProcessResult>();
        run.SetupGet(r => r.FinalState).Returns(new ProcessStateKinds.Pending());
        return GenericResult<IProcessResult>.Success(run.Object);
    }

    private static IGenericResult<IProcessResult> Refused(bool retryable)
    {
        var code = new Mock<IResultCode>();
        code.SetupGet(c => c.IsRetryable).Returns(retryable);
        code.SetupGet(c => c.Name).Returns("Refused");
        var refused = new Mock<IGenericResult<IProcessResult>>();
        refused.SetupGet(r => r.IsSuccess).Returns(false);
        refused.SetupGet(r => r.IsFailure).Returns(true);
        refused.SetupGet(r => r.Code).Returns(code.Object);
        refused.SetupGet(r => r.CurrentMessage).Returns("The ETL host did not accept the run");
        return refused.Object;
    }

    private Task RunTheFireSentAgain()
    {
        var sent = _sentAgain.ShouldHaveSingleItem();
        return Run(sent.Job, sent.Trigger);
    }

    // One execution of the job, as Quartz makes it.
    private Task Run(IJobDetail job, ITrigger? trigger)
    {
        var data = new JobDataMap();
        foreach (var pair in job.JobDataMap)
            data[pair.Key] = pair.Value;
        if (trigger is not null)
        {
            foreach (var pair in trigger.JobDataMap)
                data[pair.Key] = pair.Value;
        }

        var context = new Mock<IJobExecutionContext>();
        context.SetupGet(c => c.JobDetail).Returns(job);
        context.SetupGet(c => c.MergedJobDataMap).Returns(data);
        context.SetupGet(c => c.ScheduledFireTimeUtc).Returns(trigger is null ? Due : trigger.StartTimeUtc);
        context.SetupGet(c => c.FireTimeUtc).Returns(DateTimeOffset.UtcNow);
        context.SetupGet(c => c.Scheduler).Returns(_quartz.Object);
        context.SetupGet(c => c.CancellationToken).Returns(TestContext.Current.CancellationToken);

        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(e => e.ApplicationName).Returns("Reference.Scheduler");
        var policies = new Mock<IPolicies>();
        policies.Setup(p => p.HoldsAt(It.IsAny<IEvaluationSubjectKind>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<PolicyHold>>.Success([]));
        var runs = new Mock<IScheduleRunRecorder>();
        runs.Setup(r => r.RecordRun(
                It.IsAny<IScheduleImplementationConfiguration>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(), It.IsAny<string>(), It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult.Success());
        return new ScheduledPipelineJob(
            _etl.Object, _recorder.Object, new AuthenticationContextAccessor(), _schedules.Object, runs.Object, environment.Object, new Mock<ISlotRole>().Object, policies.Object,
            _items.Tracker).Execute(context.Object);
    }

    // Says how the pass ended.
    private sealed class PassLogger : ILogger<QuartzReconciliationService>
    {
        private readonly TaskCompletionSource<bool> _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<bool> Completed => _ended.Task;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (eventId.Id is 543 or 549)
                _ended.TrySetResult(eventId.Id == 543);
        }
    }
}
