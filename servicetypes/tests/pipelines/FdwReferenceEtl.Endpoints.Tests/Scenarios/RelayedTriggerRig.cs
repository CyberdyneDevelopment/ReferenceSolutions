using System.Security.Claims;
using Fdw.Claims.Abstractions;
using Fdw.Commands.Data.Abstractions;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Messages;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Operations.Abstractions.TypeCollections.Execution;
using Fdw.Operations.Abstractions.TypeCollections.ExecutionStateOptions;
using Fdw.Operations.Execution;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Authorization.Abstractions;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Etl.Abstractions;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Etl.Execution;
using Fdw.Services.Etl.Graphs;
using Fdw.Services.Etl.Logging;
using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Pipelines;
using Fdw.Services.Pipelines.Abstractions;
using Fdw.Services.Pipelines.Abstractions.Runs;
using Fdw.Services.Pipelines.Notifications;
using FdwReferenceEtlJobs.Endpoints;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Fdw.Services.Hosts.Abstractions;

namespace FdwReferenceEtl.Endpoints.Tests.Scenarios;

/// <summary>
/// The trigger of RelayedTriggerTenant.feature (FDW-7410, FDW-8673), built over strict mocks: each step the trigger takes is kept with the authentication context it was
/// taken in, and each fire the schedule's grant was read for.
/// </summary>
internal sealed class RelayedTriggerRig
{
    /// <summary>The tenant the request relays.</summary>
    public static readonly Guid Relayed = Guid.Parse("00000000-0000-0000-0000-0000000000b1");

    /// <summary>The run of another call for the same fire.</summary>
    public static readonly Guid OtherRun = Guid.Parse("00000000-0000-0000-0000-0000000000e1");

    /// <summary>The pipeline the fire is of.</summary>
    public static readonly Guid PipelineId = Guid.Parse("00000000-0000-0000-0000-0000000000c1");

    private static readonly Guid OwnTenant = Guid.Parse("00000000-0000-0000-0000-0000000000b2");
    private static readonly Guid OwnPerson = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid Schedule = Guid.Parse("00000000-0000-0000-0000-0000000000d1");

    /// <summary>Initializes a new instance of the <see cref="RelayedTriggerRig"/> class over the scenario's accessor.</summary>
    public RelayedTriggerRig(RigAccessor accessor)
    {
        Accessor = accessor;
    }

    /// <summary>Gets the authentication context the trigger opens its views in.</summary>
    public RigAccessor Accessor { get; }

    /// <summary>Gets each step the trigger took, with the context it was taken in, in order.</summary>
    public List<(string Step, IAuthenticationContext? Context)> Seen { get; } = [];

    /// <summary>Gets each fire the schedule's grant was read for.</summary>
    public List<ScheduledFire> Fires { get; } = [];

    /// <summary>Gets or sets what the schedule's grant answers (FDW-6144, FDW-8673): by default a grant of no person.</summary>
    public IGenericResult<ScheduledRunPerson> Grant { get; set; } = GenericResult<ScheduledRunPerson>.Success(new ScheduledRunPerson(null));

    /// <summary>Gets each run the trigger stored.</summary>
    public List<PipelineRunToAccept> Accepted { get; } = [];

    /// <summary>Gets each run the trigger started.</summary>
    public List<PipelineStart> Started { get; } = [];

    /// <summary>Gets or sets the run stored for the fire before the trigger is called.</summary>
    public Guid? EarlierRun { get; set; }

    /// <summary>Gets or sets the run another call stores for the fire while this one is judged.</summary>
    public Guid? RunStoredMeanwhile { get; set; }

    /// <summary>Gets or sets a value indicating whether the queue is full.</summary>
    public bool QueueFull { get; set; }

    /// <summary>Gets or sets a value indicating whether a stored run can be taken back.</summary>
    public bool TakesBack { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the pipeline requires approval.</summary>
    public bool NeedsApproval { get; set; }

    /// <summary>A person of a tenant of their own: the token states the tenant, so the request's TenantId is not read.</summary>
    public static ClaimsPrincipal PersonOfOwnTenant() => new(new ClaimsIdentity(
        [new Claim(ClaimDefinitions.sub.Name, OwnPerson.ToString()), new Claim(ClaimDefinitions.tenantId.Name, OwnTenant.ToString())], "Test"));

    /// <summary>What the scheduler's token is: a subject that is no id, the service role its entry confers, and no tenant.</summary>
    public static ClaimsPrincipal Scheduler() => new(new ClaimsIdentity(
        [new Claim(ClaimDefinitions.sub.Name, "rig-scheduler-service"), new Claim(ClaimDefinitions.roles.Name, "ServicePipelineRunner")], "Test"));

    /// <summary>A scheduled fire of the pipeline, relaying the tenant given or none.</summary>
    public static UnifiedTriggerRequest Fire(Guid? tenant) => new()
    {
        Name = "monthly-sales",
        TriggerSource = "Scheduled",
        TriggerKey = "schedule-1:fire-1",
        TriggerKeyFireTime = DateTimeOffset.UnixEpoch,
        ScheduleId = Schedule,
        TenantId = tenant,
        RunRoles = ["analyst"],
    };

    /// <summary>The trigger, with the schedule's grant as it stands.</summary>
    public PipelineTrigger Build()
    {
        var pipeline = StartablePipeline.Of(PipelineId, "monthly-sales");
        pipeline.RequireApprovalToRun = NeedsApproval;
        var configurations = new Mock<IPipelineConfigurationProvider>(MockBehavior.Strict);
        configurations
            .Setup(c => c.Get(pipeline.Name, It.IsAny<int>(), It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()))
            .Callback(() => See("read the pipeline"))
            .ReturnsAsync(GenericResult<IPipelineImplementationConfiguration>.Success(pipeline));
        var pipelines = new Mock<IEtlPipelineProvider>(MockBehavior.Strict);
        pipelines
            .Setup(p => p.Get(PipelineId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IEtlPipeline>.Success(new Mock<IEtlPipeline>().Object));

        var grants = new Mock<IRoleGrants>(MockBehavior.Strict);
        grants
            .Setup(g => g.Get(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .Callback(() => See("judge the run roles"))
            .ReturnsAsync(GenericResult<IReadOnlyCollection<string>>.Success([]));

        var runAs = new Mock<IScheduleRunAs>(MockBehavior.Strict);
        runAs
            .Setup(r => r.Resolve(It.IsAny<ScheduledFire>(), It.IsAny<CancellationToken>()))
            .Callback<ScheduledFire, CancellationToken>((fire, _) =>
            {
                See("read the schedule's grant");
                Fires.Add(fire);
            })
            .ReturnsAsync(Grant);

        var runs = new Mock<IPipelineRuns>(MockBehavior.Strict);
        runs
            .Setup(r => r.Start(It.IsAny<PipelineStart>(), It.IsAny<CancellationToken>()))
            .Callback((PipelineStart start, CancellationToken _) =>
            {
                See("start the run");
                Started.Add(start);
            })
            .ReturnsAsync((PipelineStart start, CancellationToken _) => QueueFull
                ? GenericResult<Guid>.Failure(PipelineRunStartLog.OpenedRunQueueFull(NullLogger.Instance, "the queue is full"))
                : GenericResult<Guid>.Success(start.Opened.ShouldNotBeNull().ExecutionId));
        var holds = new Mock<IPipelineRunHolds>(MockBehavior.Strict);
        holds.Setup(h => h.Hold(It.IsAny<PipelineExecutionRequest>())).Callback(() => See("hold the run")).Returns(true);

        return new PipelineTrigger(
            Acceptance(),
            pipelines.Object,
            configurations.Object,
            Accessor,
            runs.Object,
            holds.Object,
            new Mock<IPipelineStatusBroadcaster>().Object,
            new PipelineRunAuthority(
                grants.Object,
                new Mock<IDataSetConfigurationProvider>(MockBehavior.Strict).Object,
                new Mock<IConnectionConfigurationProvider>(MockBehavior.Strict).Object,
                new Mock<IDataStoreProvider>(MockBehavior.Strict).Object,
                new Mock<IUnrecordedContainerJudgment>(MockBehavior.Strict).Object,
                new Mock<IDataSetNestingCheck>(MockBehavior.Strict).Object,
                new Mock<IDataStoreRunWrites>(MockBehavior.Strict).Object,
                new Mock<ITenantProvider>(MockBehavior.Strict).Object,
                Accessor),
            runAs.Object,
            Choices(),
            new Mock<IPipelineTenants>(MockBehavior.Strict).Object,
            NullLogger.Instance);
    }

    // The shipped choice, the person's own tenant: a person of a tenant of their own reads it, and a call with no person behind it never does (FDW-8428).
    private static IManualTriggerTenants Choices()
    {
        var choices = new Mock<IManualTriggerTenants>(MockBehavior.Strict);
        choices.Setup(c => c.Current(It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<IRunTenantChoice>.Success(RunTenantChoices.ByName("Caller")));
        return choices.Object;
    }

    private void See(string step) => Seen.Add((step, Accessor.Current));

    private IPipelineRunAcceptance Acceptance()
    {
        var acceptance = new Mock<IPipelineRunAcceptance>(MockBehavior.Strict);
        acceptance
            .Setup(a => a.EarlierRun(It.IsAny<PipelineFireKey>(), It.IsAny<CancellationToken>()))
            .Callback(() => See("look for the key"))
            .ReturnsAsync(GenericResult<Guid?>.Success(EarlierRun));
        acceptance
            .Setup(a => a.Accept(It.IsAny<PipelineRunToAccept>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PipelineRunToAccept run, CancellationToken _) =>
            {
                See("store the run");
                Accepted.Add(run);
                return GenericResult<PipelineRunAccepted>.Success(RunStoredMeanwhile is { } other
                    ? new PipelineRunAccepted(other, null, null)
                    : new PipelineRunAccepted(run.Request.ExecutionId, run.Request.AsStored(run.RunMode, true), () => See("let go of the run")));
            });
        acceptance
            .Setup(a => a.Refuse(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Callback(() => See("take back the run"))
            .ReturnsAsync(() => TakesBack ? GenericResult.Success() : GenericResult.Failure(new GenericMessage("the run has started")));
        return acceptance.Object;
    }
}
