using System.Globalization;
using Fdw.Messages;
using Fdw.Operations.Abstractions.Evaluations;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Operations.Abstractions.Policies;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Execution.Abstractions;
using Fdw.Services.Execution.Abstractions.OptionTypes;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using FdwReferenceSchedulers.Quartz.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;
using Reqnroll;

namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>
/// The steps of ScheduledFires.feature: how Quartz builds the scheduled job (FDW-1055), which fire reaches the handler and for which time (FDW-3788, FDW-4293, FDW-4387),
/// what is recorded (FDW-4598, FDW-6144), the context a fire runs in (FDW-9242), the fire a policy keeps paused (FDW-9493), and the fire's execution item (FDW-9505).
/// </summary>
[Binding]
internal sealed class ScheduledFireSteps : IDisposable
{
    private const string ProcessId = "Nightly";
    private const string ScheduleName = "NightlySchedule";

    private static readonly DateTimeOffset ScheduledFor = new(2026, 11, 8, 2, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fired = ScheduledFor.AddSeconds(1);
    private static readonly Guid ScheduleDurableId = Guid.Parse("01a1be2a-1344-7419-866c-a8bd65bf4a7b");
    private static readonly string ScheduleKey = ScheduleDurableId.ToString("D");
    private static readonly Guid FireItemId = Guid.Parse("01a1be2a-9505-7000-8000-000000000001");

    private readonly Mock<IGenericScheduledExecutionHandler> _handler = new();
    private readonly Mock<IScheduleRunRecorder> _recorder = new();
    private readonly Mock<IScheduleConfigurationProvider> _schedules = new();
    private readonly Mock<IPolicies> _policies = new();
    private readonly Mock<IScheduleFireRecorder> _fireRecorder = new();
    private readonly Mock<IExecutionTracker> _tracker = new();
    private readonly AuthenticationContextAccessor _accessor = new();
    private readonly List<(IEvaluationSubjectKind Kind, Guid SubjectId, Guid TenantId, DateTimeOffset At)> _holdsReadFor = [];
    private readonly List<LoggedLine> _logged = [];
    private readonly JobDataMap _fireData = [];

    // What the job's own data map holds under ScheduleId, and the job's key: an Id and a built key by default,
    // the schedule's name for both when a job an old database stored under the name fires.
    private string _storedScheduleId = ScheduleKey;
    private string _jobKeyName = "job";

    private ServiceProvider? _container;
    private Func<ScheduledPipelineJob>? _build;
    private ScheduledPipelineJob? _built;
    private Exception? _thrown;
    private IAuthenticationContext? _contextWhenTheHandlerRan;

    public ScheduledFireSteps()
    {
        var state = new Mock<IProcessState>();
        state.SetupGet(s => s.Name).Returns("Pending");
        var processResult = new Mock<IProcessResult>();
        processResult.SetupGet(p => p.FinalState).Returns(state.Object);
        var started = new Mock<IGenericResult<IProcessResult>>();
        started.SetupGet(r => r.IsSuccess).Returns(true);
        started.SetupGet(r => r.Value).Returns(processResult.Object);
        _handler
            .Setup(h => h.ExecuteScheduledProcess(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<Guid?>(),
                It.IsAny<IReadOnlyDictionary<string, object>?>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                _contextWhenTheHandlerRan = _accessor.Current;
                return Task.FromResult(started.Object);
            });

        _fireRecorder
            .Setup(r => r.Opened(It.IsAny<ScheduleFire>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<Guid?>.Success(FireItemId));
        _fireRecorder
            .Setup(r => r.Closed(It.IsAny<ScheduleFire>(), It.IsAny<Guid?>(), It.IsAny<IProcessState>(), It.IsAny<IGenericResult?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult.Success());
        _recorder
            .Setup(r => r.RecordRun(
                It.IsAny<IScheduleImplementationConfiguration>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(), It.IsAny<string>(), It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult.Success());
        HoldsAnswer(GenericResult<IReadOnlyList<PolicyHold>>.Success([]));
    }

    public void Dispose() => _container?.Dispose();

    [Given("a container that registers the job's services and no data gateway")]
    public void AContainerWithoutADataGateway()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(new Mock<IDataGatewayProvider>().Object);
        services.AddSingleton(new Mock<IScheduleFireRecorder>().Object);
        services.AddSingleton(new Mock<IGenericScheduledExecutionHandler>().Object);
        services.AddSingleton(new Mock<IAuthenticationContextAccessor>().Object);
        services.AddSingleton(new Mock<IScheduleConfigurationProvider>().Object);
        services.AddSingleton(new Mock<IScheduleRunRecorder>().Object);
        services.AddSingleton(new Mock<IHostEnvironment>().Object);
        services.AddSingleton(new Mock<ISlotRole>().Object);
        services.AddSingleton(new Mock<IPolicies>().Object);
        services.AddSingleton(new Mock<IExecutionTracker>().Object);
        services.AddTransient<ScheduledPipelineJob>();
        _container = services.BuildServiceProvider(validateScopes: true);
    }

    [When("the container is asked for the job")]
    public void TheContainerIsAskedForTheJob() => _built = _container!.GetRequiredService<ScheduledPipelineJob>();

    [Then("the job is built")]
    public void TheJobIsBuilt() => Assert.NotNull(_built);

    [Then("the job's constructor asks for no data gateway")]
    public void TheConstructorAsksForNoDataGateway()
        => Assert.DoesNotContain(
            typeof(ScheduledPipelineJob).GetConstructors().SelectMany(constructor => constructor.GetParameters()).Select(parameter => parameter.ParameterType),
            type => type == typeof(IDataGateway));

    [Given("the job's services without the fire recorder")]
    public void WithoutTheFireRecorder()
        => _build = () => new ScheduledPipelineJob(_handler.Object, null!, _accessor, _schedules.Object, _recorder.Object, new Mock<IHostEnvironment>().Object, new Mock<ISlotRole>().Object, _policies.Object, _tracker.Object);

    [Given("the job's services without the schedule provider")]
    public void WithoutTheScheduleProvider()
        => _build = () => new ScheduledPipelineJob(_handler.Object, _fireRecorder.Object, _accessor, null!, _recorder.Object, new Mock<IHostEnvironment>().Object, new Mock<ISlotRole>().Object, _policies.Object, _tracker.Object);

    [Given("the job's services without the run recorder")]
    public void WithoutTheRunRecorder()
        => _build = () => new ScheduledPipelineJob(_handler.Object, _fireRecorder.Object, _accessor, _schedules.Object, null!, new Mock<IHostEnvironment>().Object, new Mock<ISlotRole>().Object, _policies.Object, _tracker.Object);

    [Given("the job's services without the policies")]
    public void WithoutThePolicies()
        => _build = () => new ScheduledPipelineJob(_handler.Object, _fireRecorder.Object, _accessor, _schedules.Object, _recorder.Object, new Mock<IHostEnvironment>().Object, new Mock<ISlotRole>().Object, null!, _tracker.Object);

    [When("the job is built by hand")]
    public void TheJobIsBuiltByHand() => _thrown = Record.Exception(() => _build!());

    [Then("building it throws for the missing fire recorder")]
    [Then("building it throws for the missing schedule provider")]
    [Then("building it throws for the missing run recorder")]
    [Then("building it throws for the missing policies")]
    public void BuildingItThrows() => Assert.IsType<ArgumentNullException>(_thrown);

    [Given("a schedule that states no tenant")]
    public void AScheduleThatStatesNoTenant() => ScheduleRow(null);

    [Given("a schedule of the tenant {string}")]
    public void AScheduleOfTheTenant(string tenant) => ScheduleRow(Guid.Parse(tenant));

    [Given("a schedule whose row cannot be read")]
    public void AScheduleWhoseRowCannotBeRead()
        => _schedules
            .Setup(s => s.Get(ScheduleDurableId, ConfigurationLevels.WholeAggregate, It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IScheduleImplementationConfiguration>.Failure(new GenericMessage("The schedule row could not be read")));

    [Given("its pipeline fails to start")]
    public void ItsPipelineFailsToStart()
    {
        var failed = new Mock<IGenericResult<IProcessResult>>();
        failed.SetupGet(r => r.IsSuccess).Returns(false);
        _handler
            .Setup(h => h.ExecuteScheduledProcess(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<Guid?>(),
                It.IsAny<IReadOnlyDictionary<string, object>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(failed.Object);
    }

    // The client's failure as ApiClientBase builds one for a refused call: its own code on its message, the host's code in its details.
    [Given("the ETL client answers the trigger {string}, relaying the host's code {string} and the text {string}")]
    public void TheEtlClientAnswersRelaying(string code, string relayed, string text)
    {
        var refused = new Mock<IGenericResult<IProcessResult>>();
        refused.SetupGet(r => r.IsSuccess).Returns(false);
        refused.SetupGet(r => r.IsFailure).Returns(true);
        refused.SetupGet(r => r.Messages).Returns([new GenericMessage(MessageSeverity.Error, text, code)]);
        refused.SetupGet(r => r.CurrentMessage).Returns(text);
        refused.SetupGet(r => r.Details).Returns(ResultDetails.Create(ResultDetailKeys.UpstreamCode, relayed));
        _handler
            .Setup(h => h.ExecuteScheduledProcess(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<Guid?>(),
                It.IsAny<IReadOnlyDictionary<string, object>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(refused.Object);
    }

    [Then("the fire is closed as {string} with the code {string}")]
    public void TheFireIsClosedWithTheCode(string status, string code)
        => _fireRecorder.Verify(r => r.Closed(
            It.Is<ScheduleFire>(f => f.ScheduleId == ScheduleDurableId), FireItemId, It.Is<IProcessState>(o => o.Name == status),
            It.Is<IGenericResult?>(reason => reason != null && reason.ReasonCode() == code), It.IsAny<CancellationToken>()), Times.Once);

    [Given("the evaluation {string} paused it until {string}")]
    public void TheEvaluationPausedItUntil(string evaluation, string until)
        => HoldsAnswer(GenericResult<IReadOnlyList<PolicyHold>>.Success(
            [new PolicyHold(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), "Schedule", ScheduleDurableId, evaluation, ScheduledFor.AddHours(-1), Time(until), null, null, "pause for a time")]));

    [Given("its holds cannot be read")]
    public void ItsHoldsCannotBeRead()
        => HoldsAnswer(GenericResult<IReadOnlyList<PolicyHold>>.Failure(new GenericMessage("The holds could not be read")));

    [When("the schedule fires with no fire data")]
    public Task TheScheduleFiresWithNoFireData() => Fire();

    [When("a job stored under the schedule's name fires")]
    public Task AJobStoredUnderTheNameFires()
    {
        // As an old database holds it: the job's own data map carries the schedule's name under ScheduleId,
        // and the job key is that name, so the job reads a name where it expects an Id.
        _storedScheduleId = ScheduleName;
        _jobKeyName = ScheduleName;
        return Fire();
    }

    [When("the schedule fires as a catch-up due {string}")]
    public Task TheScheduleFiresAsACatchUp(string due)
    {
        _fireData[ScheduledPipelineJob.CatchupDueKey] = due;
        return Fire();
    }

    [When("the schedule fires as retry {int} of the fire at {string}")]
    public Task TheScheduleFiresAsARetry(int attempt, string retried)
    {
        _fireData[ScheduledPipelineJob.RetryAttemptKey] = attempt.ToString(CultureInfo.InvariantCulture);
        _fireData[ScheduledPipelineJob.RetriedFireKey] = retried;
        return Fire();
    }

    [When("the schedule fires as retry {int} with no time of the fire it retries")]
    public Task TheScheduleFiresAsARetryWithoutItsFire(int attempt)
    {
        _fireData[ScheduledPipelineJob.RetryAttemptKey] = attempt.ToString(CultureInfo.InvariantCulture);
        return Fire();
    }

    [Then("its pipeline is started for {string}")]
    public void ItsPipelineIsStartedFor(string scheduledFor)
        => _handler.Verify(h => h.ExecuteScheduledProcess(
            ProcessId, ScheduleKey, Time(scheduledFor).UtcDateTime, Fired.UtcDateTime, It.IsAny<Guid?>(),
            It.IsAny<IReadOnlyDictionary<string, object>?>(), It.IsAny<CancellationToken>()), Times.Once);

    [Then("no pipeline is started")]
    public void NoPipelineIsStarted()
        => _handler.Verify(h => h.ExecuteScheduledProcess(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<Guid?>(),
            It.IsAny<IReadOnlyDictionary<string, object>?>(), It.IsAny<CancellationToken>()), Times.Never);

    [Then("no run is recorded on the schedule")]
    public void NoRunIsRecorded()
        => _recorder.Verify(r => r.RecordRun(
            It.IsAny<IScheduleImplementationConfiguration>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(), It.IsAny<string>(), It.IsAny<bool>(),
            It.IsAny<CancellationToken>()), Times.Never);

    [Then("the recorder is given the fire at {string}, the next run at {string} and no failure")]
    public void TheRecorderIsGivenTheFire(string fired, string next)
        => _recorder.Verify(r => r.RecordRun(
            It.Is<IScheduleImplementationConfiguration>(s => s.Id == ScheduleDurableId), It.IsAny<DateTimeOffset>(), Time(fired), Time(next), It.IsAny<string>(), false,
            It.IsAny<CancellationToken>()), Times.Once);

    [Then("the recorder is given a {string} fire that counts as failed")]
    public void TheRecorderIsGivenAFailedFire(string status)
        => _recorder.Verify(r => r.RecordRun(
            It.Is<IScheduleImplementationConfiguration>(s => s.Id == ScheduleDurableId), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset?>(), status, true,
            It.IsAny<CancellationToken>()), Times.Once);

    [Then("the pipeline ran in the system context of the tenant {string}")]
    public void ThePipelineRanForTheTenant(string tenant)
    {
        Assert.NotNull(_contextWhenTheHandlerRan);
        Assert.True(_contextWhenTheHandlerRan.IsSystemContext);
        Assert.Equal(Guid.Parse(tenant), _contextWhenTheHandlerRan.ActiveTenantId);
    }

    [Then("the pipeline ran in the system context with no tenant")]
    public void ThePipelineRanWithNoTenant()
    {
        Assert.NotNull(_contextWhenTheHandlerRan);
        Assert.True(_contextWhenTheHandlerRan.IsSystemContext);
        Assert.Null(_contextWhenTheHandlerRan.ActiveTenantId);
    }

    [Then("the context the fire ran in is gone after it")]
    public void TheContextIsGone() => Assert.Null(_accessor.Current);

    [Then("the fire is closed as {string}, naming {string}")]
    public void TheFireIsClosedNaming(string status, string evaluation)
        => _fireRecorder.Verify(r => r.Closed(
            It.Is<ScheduleFire>(f => f.ScheduleId == ScheduleDurableId), FireItemId, It.Is<IProcessState>(o => o.Name == status),
            It.Is<IGenericResult?>(reason => reason != null && reason.FailureReason().Message.Contains(evaluation, StringComparison.Ordinal)), It.IsAny<CancellationToken>()), Times.Once);

    [Given("the fire recorder cannot open an item")]
    public void TheFireRecorderCannotOpenAnItem()
        => _fireRecorder
            .Setup(r => r.Opened(It.IsAny<ScheduleFire>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<Guid?>.Failure(new GenericMessage("No item was opened")));

    [Then("the fire of the schedule is opened, due at {string}")]
    public void TheFireIsOpenedDueAt(string due)
        => _fireRecorder.Verify(r => r.Opened(
            It.Is<ScheduleFire>(f => f.ScheduleId == ScheduleDurableId && f.ScheduleName == ScheduleName && f.ScheduledFireTime == Time(due).UtcDateTime),
            It.IsAny<CancellationToken>()), Times.Once);

    [Then("no fire is opened")]
    public void NoFireIsOpened()
        => _fireRecorder.Verify(r => r.Opened(It.IsAny<ScheduleFire>(), It.IsAny<CancellationToken>()), Times.Never);

    [Then("the fire is not closed")]
    public void TheFireIsNotClosed()
        => _fireRecorder.Verify(r => r.Closed(
            It.IsAny<ScheduleFire>(), It.IsAny<Guid?>(), It.IsAny<IProcessState>(), It.IsAny<IGenericResult?>(), It.IsAny<CancellationToken>()), Times.Never);

    [Then("its pipeline is started under the fire's item")]
    public void ItsPipelineIsStartedUnderTheFire()
        => _handler.Verify(h => h.ExecuteScheduledProcess(
            ProcessId, ScheduleKey, It.IsAny<DateTime>(), It.IsAny<DateTime>(), FireItemId,
            It.IsAny<IReadOnlyDictionary<string, object>?>(), It.IsAny<CancellationToken>()), Times.Once);

    [Then("its pipeline is started under no item")]
    public void ItsPipelineIsStartedUnderNoItem()
        => _handler.Verify(h => h.ExecuteScheduledProcess(
            ProcessId, ScheduleKey, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.Is<Guid?>(parent => parent == null),
            It.IsAny<IReadOnlyDictionary<string, object>?>(), It.IsAny<CancellationToken>()), Times.Once);

    [Then("the fire is closed as {string}")]
    public void TheFireIsClosedAs(string status)
        => _fireRecorder.Verify(r => r.Closed(
            It.Is<ScheduleFire>(f => f.ScheduleId == ScheduleDurableId), FireItemId, It.Is<IProcessState>(o => o.Name == status),
            It.IsAny<IGenericResult?>(), It.IsAny<CancellationToken>()), Times.Once);

    [Then("the fire is closed with no item as {string}")]
    public void TheFireIsClosedWithNoItemAs(string status)
        => _fireRecorder.Verify(r => r.Closed(
            It.Is<ScheduleFire>(f => f.ScheduleId == ScheduleDurableId), It.Is<Guid?>(item => item == null), It.Is<IProcessState>(o => o.Name == status),
            It.IsAny<IGenericResult?>(), It.IsAny<CancellationToken>()), Times.Once);

    [Then("the job logged the line {int}")]
    public void TheJobLoggedTheLine(int eventId) => Assert.Contains(_logged, line => line.EventId == eventId);

    [Then("the job logged the code {string}")]
    public void TheJobLoggedTheCode(string code) => Assert.Contains(_logged, line => string.Equals(line.Code, code, StringComparison.Ordinal));

    [Then("the holds were read for the {string} subject of the schedule at {string}")]
    public void TheHoldsWereReadFor(string kind, string at)
    {
        var subject = Assert.Single(_holdsReadFor);
        Assert.Equal(kind, subject.Kind.Name);
        Assert.Equal(ScheduleDurableId, subject.SubjectId);
        Assert.Equal(Time(at), subject.At);
    }

    [Then("no hold was read")]
    public void NoHoldWasRead() => Assert.Empty(_holdsReadFor);

    private static DateTimeOffset Time(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    private void HoldsAnswer(IGenericResult<IReadOnlyList<PolicyHold>> answer)
        => _policies
            .Setup(p => p.HoldsAt(It.IsAny<IEvaluationSubjectKind>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Callback<IEvaluationSubjectKind, Guid, Guid, DateTimeOffset, CancellationToken>((kind, subjectId, tenantId, at, _) => _holdsReadFor.Add((kind, subjectId, tenantId, at)))
            .ReturnsAsync(answer);

    private void ScheduleRow(Guid? tenant)
    {
        var schedule = new Mock<IScheduleImplementationConfiguration>();
        schedule.SetupGet(s => s.Id).Returns(ScheduleDurableId);
        schedule.SetupGet(s => s.Name).Returns(ScheduleName);
        schedule.SetupGet(s => s.TenantId).Returns(tenant);
        _schedules
            .Setup(s => s.Get(ScheduleDurableId, ConfigurationLevels.WholeAggregate, It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IScheduleImplementationConfiguration>.Success(schedule.Object));
    }

    private Task Fire()
    {
        var job = new ScheduledPipelineJob(
            _handler.Object, _fireRecorder.Object, _accessor, _schedules.Object, _recorder.Object, new Mock<IHostEnvironment>().Object, new Mock<ISlotRole>().Object, _policies.Object,
            _tracker.Object, new JobLogger(_logged));
        var jobData = new JobDataMap
        {
            [ScheduledPipelineJob.ProcessIdKey] = ProcessId,
            [ScheduledPipelineJob.ScheduleIdKey] = _storedScheduleId,
            [ScheduledPipelineJob.DataStoreNameKey] = "Main",
            [ScheduledPipelineJob.PathNameKey] = "sched",
            [ScheduledPipelineJob.ScheduleContainerNameKey] = "Schedule",
        };

        // Why built by copying: JobDataMap implements IDictionary<string, object> and IDictionary, so passing it to the JobDataMap constructor is ambiguous (CS0121).
        var merged = new JobDataMap();
        foreach (var pair in jobData.Concat(_fireData))
        {
            merged[pair.Key] = pair.Value;
        }

        var scheduler = new Mock<IScheduler>();
        var context = new Mock<IJobExecutionContext>();
        context.SetupGet(c => c.JobDetail).Returns(JobBuilder.Create<ScheduledPipelineJob>().WithIdentity(_jobKeyName, "group").UsingJobData(jobData).Build());
        context.SetupGet(c => c.MergedJobDataMap).Returns(merged);
        context.SetupGet(c => c.ScheduledFireTimeUtc).Returns(ScheduledFor);
        context.SetupGet(c => c.FireTimeUtc).Returns(Fired);
        context.SetupGet(c => c.NextFireTimeUtc).Returns(ScheduledFor.AddDays(1));
        context.SetupGet(c => c.Scheduler).Returns(scheduler.Object);
        context.SetupGet(c => c.CancellationToken).Returns(TestContext.Current.CancellationToken);
        return job.Execute(context.Object);
    }

    // Keeps the lines the job writes, by event id.
    private sealed class JobLogger : ILogger<ScheduledPipelineJob>
    {
        private readonly List<LoggedLine> _lines;

        public JobLogger(List<LoggedLine> lines) => _lines = lines;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => _lines.Add(new LoggedLine(eventId.Id, formatter(state, exception)));
    }
}
