using System.Security.Claims;
using Fdw.Claims.Abstractions;
using Fdw.Commands.Data.Abstractions;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Operations.Execution;
using Fdw.Operations.Abstractions.TypeCollections.Execution;
using Fdw.Operations.Abstractions.TypeCollections.ExecutionStateOptions;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Authorization.Abstractions;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Etl.Abstractions;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Etl.Execution;
using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Etl.Graphs;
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
/// The trigger of FDW-8474's scenarios, built as PipelineTriggerRelayedTenantTests builds it, and the runs it stores. Everything the trigger
/// reads is answered.
/// </summary>
internal sealed class RunScheduleRig
{
    private static readonly Guid Tenant = Guid.Parse("00000000-0000-0000-0000-0000000000b1");
    private static readonly Guid PipelineId = Guid.Parse("00000000-0000-0000-0000-0000000000c1");
    private static readonly Guid ExecutionId = Guid.Parse("00000000-0000-0000-0000-0000000000e1");

    /// <summary>Initializes a new instance of the <see cref="RunScheduleRig"/> class.</summary>
    public RunScheduleRig()
    {
        Trigger = Build();
    }

    /// <summary>Gets the trigger.</summary>
    public PipelineTrigger Trigger { get; }

    /// <summary>Gets the runs the trigger stored, in order.</summary>
    public List<PipelineRunToAccept> Accepted { get; } = [];

    /// <summary>Gets or sets the request the scenario states.</summary>
    public UnifiedTriggerRequest? Request { get; set; }

    /// <summary>What the scheduler's token is: a subject that is no Guid, the service role its entry confers, and no tenant.</summary>
    public static ClaimsPrincipal Scheduler() => new(new ClaimsIdentity(
        [new Claim(ClaimDefinitions.sub.Name, "rig-scheduler-service"), new Claim(ClaimDefinitions.roles.Name, "ServicePipelineRunner")], "Test"));

    /// <summary>The tenant a request relays.</summary>
    public static Guid RelayedTenant => Tenant;

    private PipelineTrigger Build()
    {
        var pipeline = StartablePipeline.Of(PipelineId, "monthly-sales");

        var configurations = new Mock<IPipelineConfigurationProvider>(MockBehavior.Strict);
        configurations
            .Setup(c => c.Get(pipeline.Name, It.IsAny<int>(), It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IPipelineImplementationConfiguration>.Success(pipeline));
        var pipelines = new Mock<IEtlPipelineProvider>(MockBehavior.Strict);
        pipelines
            .Setup(p => p.Get(PipelineId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IEtlPipeline>.Success(new Mock<IEtlPipeline>().Object));

        var acceptance = new Mock<IPipelineRunAcceptance>(MockBehavior.Strict);
        acceptance
            .Setup(a => a.EarlierRun(It.IsAny<PipelineFireKey>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<Guid?>.Success(null));
        acceptance
            .Setup(a => a.Accept(It.IsAny<PipelineRunToAccept>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PipelineRunToAccept run, CancellationToken _) =>
            {
                Accepted.Add(run);
                return GenericResult<PipelineRunAccepted>.Success(new PipelineRunAccepted(run.Request.ExecutionId, run.Request.AsStored(run.RunMode, true), null));
            });

        var grants = new Mock<IRoleGrants>(MockBehavior.Strict);
        grants
            .Setup(g => g.Get(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyCollection<string>>.Success([]));

        var runAs = new Mock<IScheduleRunAs>(MockBehavior.Strict);
        runAs
            .Setup(r => r.Resolve(It.IsAny<ScheduledFire>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ScheduledRunPerson>.Success(new ScheduledRunPerson(null)));

        var runs = new Mock<IPipelineRuns>(MockBehavior.Strict);
        runs
            .Setup(r => r.Start(It.IsAny<PipelineStart>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<Guid>.Success(ExecutionId));

        return new PipelineTrigger(
            acceptance.Object,
            pipelines.Object,
            configurations.Object,
            new Accessor(),
            runs.Object,
            new Mock<IPipelineRunHolds>(MockBehavior.Strict).Object,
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
                new AuthenticationContextAccessor()),
            runAs.Object,
            new Mock<IManualTriggerTenants>(MockBehavior.Strict).Object,
            new Mock<IPipelineTenants>(MockBehavior.Strict).Object,
            NullLogger.Instance);
    }

    private sealed class Accessor : IAuthenticationContextAccessor
    {
        public IAuthenticationContext? Current { get; set; }
    }
}
