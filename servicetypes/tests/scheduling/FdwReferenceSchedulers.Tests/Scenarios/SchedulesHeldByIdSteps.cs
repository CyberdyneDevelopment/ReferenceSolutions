using System.Collections.Specialized;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using FdwReferenceSchedulers.Quartz;
using FdwReferenceSchedulers.Quartz.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Quartz;
using Quartz.Impl;
using Quartz.Impl.Matchers;
using Reqnroll;

namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>The steps of SchedulesHeldById.feature (FDW-10876), over a Quartz scheduler in memory that is never started.</summary>
[Binding]
internal sealed class SchedulesHeldByIdSteps
{
    private const string Schedules = "Schedules";

    private readonly StdSchedulerFactory _engines = new(new NameValueCollection { ["quartz.scheduler.instanceName"] = Guid.NewGuid().ToString("D"), ["quartz.threadPool.maxConcurrency"] = "1" });
    private readonly List<IScheduleImplementationConfiguration> _rows = [];
    private readonly Dictionary<string, Guid> _tenants = new(StringComparer.Ordinal);
    private ISchedulerFactory? _removedThrough;

    [AfterScenario("FDW-10876")]
    public async Task TheEngineIsShutDown() => await (await _engines.GetScheduler(CancellationToken.None)).Shutdown(CancellationToken.None);

    [Given("an enabled Cron schedule {string} of the tenant {string}")]
    public void AnEnabledSchedule(string name, string tenant)
    {
        _tenants.TryAdd(tenant, Guid.CreateVersion7());
        var row = new Mock<IScheduleImplementationConfiguration>();
        row.SetupGet(r => r.Id).Returns(Guid.CreateVersion7());
        row.SetupGet(r => r.Name).Returns(name);
        row.SetupGet(r => r.TenantId).Returns(_tenants[tenant]);
        row.SetupGet(r => r.PipelineId).Returns(Guid.CreateVersion7());
        row.SetupGet(r => r.IsEnabled).Returns(true);
        row.SetupGet(r => r.ScheduleType).Returns("Cron");
        row.SetupGet(r => r.CronExpression).Returns("0 0 2 * * ?");
        row.SetupGet(r => r.TimeZoneId).Returns("UTC");
        row.SetupGet(r => r.MissedFireRule).Returns("Skip");
        _rows.Add(row.Object);
    }

    [Given("the engine still holds by name the job of {string} with its trigger, the job of {string} with none, and a fire of {string} to send again")]
    public async Task TheEngineStillHoldsByName(string triggered, string untriggered, string sentAgain)
    {
        var engine = await Engine();
        await engine.ScheduleJob(Job(triggered, Schedules), Trigger(triggered, Schedules), TestContext.Current.CancellationToken);
        await engine.AddJob(Job(untriggered, Schedules), replace: true, TestContext.Current.CancellationToken);
        var fire = $"{sentAgain}-639023040000000000";
        await engine.ScheduleJob(Job(fire, QuartzOwedFires.JobGroup), Trigger(fire, QuartzOwedFires.JobGroup), TestContext.Current.CancellationToken);
    }

    [Given("the engine cannot be reached to remove the jobs held by name")]
    public void TheEngineCannotBeReached()
    {
        var unreachable = new Mock<ISchedulerFactory>();
        unreachable.Setup(f => f.GetScheduler(It.IsAny<CancellationToken>())).ThrowsAsync(new SchedulerException("The job store cannot be read"));
        _removedThrough = unreachable.Object;
    }

    [When("the reconciliation pass runs on the engine")]
    public async Task ThePassRuns() => (await Pass()).ShouldBeTrue("the pass did not complete");

    [When("the reconciliation pass fails on the engine")]
    public async Task ThePassFails() => (await Pass()).ShouldBeFalse("the pass completed");

    [Then("the engine holds one job for each schedule, by its Id and with its own pipeline")]
    public async Task TheEngineHoldsOneJobForEach()
    {
        var engine = await Engine();
        var held = new List<(string Key, string? Schedule, string? Pipeline, int Triggers)>();
        foreach (var key in await engine.GetJobKeys(GroupMatcher<JobKey>.GroupEquals(Schedules), TestContext.Current.CancellationToken))
        {
            var job = (await engine.GetJobDetail(key, TestContext.Current.CancellationToken)).ShouldNotBeNull();
            held.Add((key.Name, job.JobDataMap.GetString(ScheduledPipelineJob.ScheduleIdKey), job.JobDataMap.GetString(ScheduledPipelineJob.ProcessIdKey),
                (await engine.GetTriggersOfJob(key, TestContext.Current.CancellationToken)).Count));
        }

        held.ShouldBe([.. _rows.Select(row => (row.Id.ToString("D"), (string?)row.Id.ToString("D"), (string?)row.PipelineId.ToString("D"), 1))], ignoreOrder: true);
    }

    [Then("the engine holds no fire to send again")]
    public async Task TheEngineHoldsNoFireToSendAgain()
        => (await (await Engine()).GetJobKeys(GroupMatcher<JobKey>.GroupEquals(QuartzOwedFires.JobGroup), TestContext.Current.CancellationToken)).ShouldBeEmpty();

    [Then("the engine holds no job")]
    public async Task TheEngineHoldsNoJob()
        => (await (await Engine()).GetJobKeys(GroupMatcher<JobKey>.AnyGroup(), TestContext.Current.CancellationToken)).ShouldBeEmpty();

    private static IJobDetail Job(string name, string group) => JobBuilder.Create<ScheduledPipelineJob>().WithIdentity(name, group).StoreDurably()
        .UsingJobData(ScheduledPipelineJob.ScheduleIdKey, name).UsingJobData(ScheduledPipelineJob.ProcessIdKey, Guid.Empty.ToString("D")).Build();

    private static ITrigger Trigger(string name, string group) => TriggerBuilder.Create().WithIdentity(name, group).WithCronSchedule("0 0 2 * * ?").Build();

    private Task<IScheduler> Engine() => _engines.GetScheduler(TestContext.Current.CancellationToken);

    // Answers whether the pass completed.
    private async Task<bool> Pass()
    {
        var role = new Mock<ISlotRole>();
        role.Setup(r => r.BackgroundWorkMayRun()).Returns(GenericResult<bool>.Success(true));
        var scheduler = new Mock<ISchedulerImplementationConfiguration>();
        scheduler.SetupGet(s => s.DataStoreName).Returns("PlatformConfiguration");
        scheduler.SetupGet(s => s.PathName).Returns("sched");
        scheduler.SetupGet(s => s.ScheduleContainerName).Returns("Schedule");
        var schedulers = new Mock<IDomainConfigurationProvider<ISchedulerImplementationConfiguration>>();
        schedulers.Setup(r => r.Get(It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<IReadOnlyList<ISchedulerImplementationConfiguration>>.Success([scheduler.Object]));
        // Reconciliation states WithoutFilledMembers now (FDW-10803); answer that GetAll overload with the no-argument setup above.
        schedulers.Setup(r => r.Get(It.IsAny<int>(), It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .Returns((int level, ConfigurationReadOptions options, CancellationToken ct) => schedulers.Object.Get(ct));
        var schedules = new Mock<IScheduleConfigurationProvider>();
        schedules.Setup(s => s.Get(ConfigurationLevels.WholeAggregate, It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<IScheduleImplementationConfiguration>>.Success(_rows));
        var engine = await Engine();
        var factory = new Mock<IQuartzSchedulingFactory>();
        factory.Setup(f => f.Create(It.IsAny<IGenericConfiguration>())).Returns(GenericResult<IFrameworkSchedulingService>.Success(
            new QuartzSchedulingService(NullLogger<QuartzSchedulingService>.Instance, engine, Mock.Of<IDataGateway>(), scheduler.Object, role.Object)));
        var logged = new PassLogger();
        using var pass = new QuartzReconciliationService(
            schedules.Object, schedulers.Object, factory.Object, new FireItems().Owed(schedules.Object, engine), new QuartzJobsHeldByName(_removedThrough is { } through ? through : _engines),
            new AuthenticationContextAccessor(), role.Object, TimeSpan.FromHours(1), logged);

        // The interval is long, so one pass runs before the stop.
        await pass.StartAsync(TestContext.Current.CancellationToken);
        var completed = await logged.Completed.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await pass.StopAsync(TestContext.Current.CancellationToken);
        return completed;
    }

    private sealed class PassLogger : ILogger<QuartzReconciliationService>
    {
        private const int CompletedEventId = 543;
        private const int NotCompletedEventId = 549;

        private readonly TaskCompletionSource<bool> _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<bool> Completed => _ended.Task;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (eventId.Id is CompletedEventId or NotCompletedEventId)
                _ended.TrySetResult(eventId.Id == CompletedEventId);
        }
    }
}
