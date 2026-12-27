using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using FdwReferenceSchedulers.Quartz;
using FdwReferenceSchedulers.Quartz.Services;
using FdwReferenceSchedulers.Quartz.Translators;
using Microsoft.Extensions.Logging;
using Quartz;
using Reqnroll;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>The steps of FireOnDemand.feature (FDW-8219).</summary>
[Binding]
internal sealed class FireOnDemandSteps
{
    private const int NotCompletedEventId = 549;
    private const int CompletedEventId = 543;

    private readonly FireOnDemandState _state;

    public FireOnDemandSteps(FireOnDemandState state) => _state = state;

    [Given("a fire whose data marks it as asked for")]
    public void AFireMarkedAsAskedFor() => _state.FireData[ScheduledPipelineJob.ManualFireKey] = bool.TrueString;

    [When("the job reads which kind of fire it is")]
    public void TheJobReadsTheKind() => _state.FireKind = ScheduledPipelineJob.ReadFireKind(_state.FireData);

    [Then("the fire is recorded as {string}")]
    public void TheFireIsRecordedAs(string triggerType)
    {
        var kind = _state.FireKind.ShouldNotBeNull();

        kind.UnreadableKey.ShouldBeNull();
        kind.TriggerType.ShouldBe(triggerType);
    }

    [Then("the fire has no scheduled time of its own and is not a retry")]
    public void TheFireHasNoScheduledTimeAndIsNotARetry()
    {
        var kind = _state.FireKind.ShouldNotBeNull();

        kind.ScheduledFireTime.ShouldBeNull();
        kind.RetryAttempt.ShouldBe(0);
    }

    [Given("an enabled {string} schedule {string} that the engine holds nothing for")]
    public void AnEnabledScheduleWithNothingLive(string kind, string name) => _state.Rows.Add(Row(name, kind));

    [Given("an enabled {string} schedule {string} that the engine holds a trigger for")]
    public void AnEnabledScheduleWithALiveTrigger(string kind, string name)
    {
        _state.Rows.Add(Row(name, kind));

        var live = new Mock<IGenericSchedule>();
        live.SetupGet(s => s.ScheduleId).Returns(_state.Ids[name].ToString("D"));
        live.SetupGet(s => s.ProcessId).Returns(PipelineId.ToString("D"));
        live.SetupGet(s => s.TriggerType).Returns("Cron");
        live.SetupGet(s => s.IsActive).Returns(true);
        _state.Live.Add(live.Object);
    }

    [When("the reconciliation pass runs")]
    public async Task TheReconciliationPassRuns()
    {
        var service = new Mock<IFrameworkSchedulingService>();
        service.Setup(s => s.GetSchedules(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyCollection<IGenericSchedule>>.Success(_state.Live));
        service.Setup(s => s.CreateSchedule(It.IsAny<IGenericSchedule>(), It.IsAny<CancellationToken>()))
            .Callback<IGenericSchedule, CancellationToken>((s, _) => _state.EngineCalls.Add($"store {_state.NameOf(s.ScheduleId)} {s.TriggerType}"))
            .ReturnsAsync(GenericResult.Success());
        service.Setup(s => s.DeleteSchedule(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, CancellationToken>((n, _) => _state.EngineCalls.Add($"delete {_state.NameOf(n)}"))
            .ReturnsAsync(GenericResult.Success());
        service.Setup(s => s.PauseSchedule(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, CancellationToken>((n, _) => _state.EngineCalls.Add($"pause {_state.NameOf(n)}"))
            .ReturnsAsync(GenericResult.Success());
        service.Setup(s => s.UpdateSchedule(It.IsAny<IGenericSchedule>(), It.IsAny<CancellationToken>()))
            .Callback<IGenericSchedule, CancellationToken>((s, _) => _state.EngineCalls.Add($"update {_state.NameOf(s.ScheduleId)}"))
            .ReturnsAsync(GenericResult.Success());
        service.Setup(s => s.ResumeSchedule(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<string, CancellationToken>((n, _) => _state.EngineCalls.Add($"resume {_state.NameOf(n)}"))
            .ReturnsAsync(GenericResult.Success());

        var schedulerRows = new Mock<IDomainConfigurationProvider<ISchedulerImplementationConfiguration>>();
        schedulerRows.Setup(r => r.Get(It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<ISchedulerImplementationConfiguration>>.Success([new Mock<ISchedulerImplementationConfiguration>().Object]));
        // Reconciliation states WithoutFilledMembers now (FDW-10803); answer that GetAll overload with the no-argument setup above.
        schedulerRows.Setup(r => r.Get(It.IsAny<int>(), It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .Returns((int level, ConfigurationReadOptions options, CancellationToken ct) => schedulerRows.Object.Get(ct));
        var factory = new Mock<IQuartzSchedulingFactory>();
        factory.Setup(f => f.Create(It.IsAny<IGenericConfiguration>())).Returns(GenericResult<IFrameworkSchedulingService>.Success(service.Object));
        var schedules = new Mock<IScheduleConfigurationProvider>();
        schedules.Setup(s => s.Get(ConfigurationLevels.WholeAggregate, It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<IScheduleImplementationConfiguration>>.Success(_state.Rows, _state.ListMessages));
        var role = new Mock<ISlotRole>();
        role.Setup(r => r.BackgroundWorkMayRun()).Returns(GenericResult<bool>.Success(true));

        var logger = new PassLogger(_state.Logged);
        var pass = new QuartzReconciliationService(
            schedules.Object, schedulerRows.Object, factory.Object, new FireItems().Owed(schedules.Object, new Mock<IScheduler>().Object), FireItems.NoneHeldByName(), new AuthenticationContextAccessor(), role.Object, TimeSpan.FromHours(1), logger);

        // Why the loop is started and stopped: a pass is the loop's own step; the interval is long, so exactly one pass runs before the stop.
        await pass.StartAsync(TestContext.Current.CancellationToken);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!logger.PassEnded && DateTime.UtcNow < deadline)
        {
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        await pass.StopAsync(TestContext.Current.CancellationToken);
        logger.Completed.ShouldBeTrue("the reconciliation pass did not complete");
    }

    [Then("the engine is asked to store {string} as a {string} schedule")]
    public void TheEngineIsAskedToStore(string name, string kind) => _state.EngineCalls.ShouldContain($"store {name} {kind}");

    [Then("the engine is not asked to pause or delete {string}")]
    public void TheEngineIsNotAskedToPauseOrDelete(string name)
    {
        _state.EngineCalls.ShouldNotContain($"pause {name}");
        _state.EngineCalls.ShouldNotContain($"delete {name}");
    }

    [Then("the engine is asked to delete {string} and then to store it as a {string} schedule")]
    public void TheEngineIsAskedToDeleteThenStore(string name, string kind) =>
        _state.EngineCalls.ShouldBe([$"delete {name}", $"store {name} {kind}"], ignoreOrder: false);

    [Given("the engine holds no job for {string}")]
    public void TheEngineHoldsNoJobFor(string name) =>
        _state.Engine.Setup(e => e.CheckExists(new JobKey(name, "Schedules"), It.IsAny<CancellationToken>())).ReturnsAsync(false);

    [Given("the engine holds the job for {string}")]
    public void TheEngineHoldsTheJobFor(string name) =>
        _state.Engine.Setup(e => e.CheckExists(new JobKey(name, "Schedules"), It.IsAny<CancellationToken>())).ReturnsAsync(true);

    [When("{string} is fired now")]
    public async Task IsFiredNow(string name)
    {
        var translated = await new QuartzTriggerScheduleTranslator()
            .Translate(new TriggerScheduleCommand(name, "PlatformConfiguration", "sched", "Schedule"), TestContext.Current.CancellationToken);

        translated.IsSuccess.ShouldBeTrue();
        _state.FireAnswer = await translated.Value!(_state.Engine.Object, TestContext.Current.CancellationToken);
    }

    [Given("the copy's role says standby")]
    public void TheRoleSaysStandby() => _state.Role = RoleAnswering(GenericResult<bool>.Success(false));

    [Given("the copy's role says live")]
    public void TheRoleSaysLive() => _state.Role = RoleAnswering(GenericResult<bool>.Success(true));

    [Given("the copy's role cannot be read")]
    public void TheRoleCannotBeRead() => _state.Role = RoleAnswering(GenericResult<bool>.Failure(
        Fdw.Services.Data.Logging.SlotRoleLog.RoleFileUnreadable(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, "/var/lib/app-slots/test/role", "gone")));

    [Given("the copy's role says live for the first fire and standby after it")]
    public void TheRoleSwapsToStandby()
    {
        var role = new Mock<ISlotRole>();
        role.SetupSequence(r => r.BackgroundWorkMayRun()).Returns(GenericResult<bool>.Success(true)).Returns(GenericResult<bool>.Success(false));
        _state.Role = role.Object;
    }

    [Given("the host declares no slot file")]
    public void TheHostDeclaresNoSlotFile()
    {
        if (Environment.GetEnvironmentVariable(Fdw.Services.Data.Configuration.SlotFile.EnvironmentVariableName) is { } declared)
            throw new InvalidOperationException($"This scenario needs a process with no slot file, and APP_SLOT_FILE is '{declared}'.");
        var real = Fdw.Services.Data.Slots.SlotRole.Create(Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
        real.IsSuccess.ShouldBeTrue(string.Concat(real.CurrentMessage));
        _state.Role = real.Value;
    }

    [When("{string} is fired through the engine")]
    public async Task IsFiredThroughTheEngine(string name) =>
        _state.FireAnswer = await Engine().TriggerSchedule(name, TestContext.Current.CancellationToken);

    [When("{string} is fired through the engine twice")]
    public async Task IsFiredThroughTheEngineTwice(string name)
    {
        var engine = Engine();
        _state.FireAnswer = await engine.TriggerSchedule(name, TestContext.Current.CancellationToken);
        _state.SecondFireAnswer = await engine.TriggerSchedule(name, TestContext.Current.CancellationToken);
    }

    [Then("the first fire is taken and the second is refused with the code {string}")]
    public void TheFirstIsTakenTheSecondRefused(string code)
    {
        _state.FireAnswer.ShouldNotBeNull().IsSuccess.ShouldBeTrue();
        var second = _state.SecondFireAnswer.ShouldNotBeNull();
        second.IsSuccess.ShouldBeFalse();
        second.FailureReason().Code.ShouldBe(code);
    }

    // The engine over the counted Quartz scheduler, with the role the scenario stated (FDW-8450).
    private QuartzSchedulingService Engine()
    {
        var configuration = new Mock<ISchedulerImplementationConfiguration>();
        configuration.SetupGet(c => c.DataStoreName).Returns("PlatformConfiguration");
        configuration.SetupGet(c => c.PathName).Returns("sched");
        configuration.SetupGet(c => c.ScheduleContainerName).Returns("Schedule");
        return new QuartzSchedulingService(
            Microsoft.Extensions.Logging.Abstractions.NullLogger<QuartzSchedulingService>.Instance, _state.Engine.Object, Mock.Of<IDataGateway>(), configuration.Object,
            _state.Role ?? throw new InvalidOperationException("The scenario states the copy's role first."));
    }

    private static ISlotRole RoleAnswering(IGenericResult<bool> answer)
    {
        var role = new Mock<ISlotRole>();
        role.Setup(r => r.BackgroundWorkMayRun()).Returns(answer);
        return role.Object;
    }

    [Then("the fire is refused with the code {string}")]
    public void TheFireIsRefusedWithTheCode(string code)
    {
        var answer = _state.FireAnswer.ShouldNotBeNull();

        answer.IsSuccess.ShouldBeFalse();

        // A refusal built from a logged message carries its code on the message; the result's own Code is set only by a failure built from a result code.
        answer.FailureReason().Code.ShouldBe(code);
    }

    [Then("the fire is taken")]
    public void TheFireIsTaken() => _state.FireAnswer.ShouldNotBeNull().IsSuccess.ShouldBeTrue();

    [Then("the engine is not asked to run the job")]
    public void TheEngineIsNotAskedToRunTheJob() =>
        _state.Engine.Verify(e => e.TriggerJob(It.IsAny<JobKey>(), It.IsAny<JobDataMap>(), It.IsAny<CancellationToken>()), Times.Never);

    [Then("the engine runs the job of {string} with the fire marked as asked for")]
    public void TheEngineRunsTheJobMarkedAsAskedFor(string name) =>
        _state.Engine.Verify(
            e => e.TriggerJob(
                new JobKey(name, "Schedules"),
                It.Is<JobDataMap>(d => d.ContainsKey(ScheduledPipelineJob.ManualFireKey)),
                It.IsAny<CancellationToken>()),
            Times.Once);

    private static readonly Guid PipelineId = Guid.Parse("0b4f3c55-6d1f-4a5e-9c2e-3f5c1a7e2d10");

    private IScheduleImplementationConfiguration Row(string name, string kind)
    {
        _state.Ids[name] = Guid.CreateVersion7();
        var row = new Mock<IScheduleImplementationConfiguration>();
        row.SetupGet(r => r.Id).Returns(_state.Ids[name]);
        row.SetupGet(r => r.Name).Returns(name);
        row.SetupGet(r => r.ScheduleType).Returns(kind);
        row.SetupGet(r => r.IsEnabled).Returns(true);
        row.SetupGet(r => r.PipelineId).Returns(PipelineId);
        row.SetupGet(r => r.TimeZoneId).Returns("America/Chicago");
        return row.Object;
    }

    // Records whether the loop logged its pass as completed or not completed.
    private sealed class PassLogger : ILogger<QuartzReconciliationService>
    {
        private readonly List<LoggedLine> _lines;

        public PassLogger(List<LoggedLine> lines) => _lines = lines;

        public bool PassEnded => Completed || NotCompleted;

        public bool Completed { get; private set; }

        private bool NotCompleted { get; set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            _lines.Add(new LoggedLine(eventId.Id, formatter(state, exception)));
            if (eventId.Id == CompletedEventId)
            {
                Completed = true;
            }
            else if (eventId.Id == NotCompletedEventId)
            {
                NotCompleted = true;
            }
        }
    }
}
