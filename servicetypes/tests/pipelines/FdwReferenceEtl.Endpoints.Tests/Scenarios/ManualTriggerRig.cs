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
/// The trigger of ManualTriggerTenant.feature (FDW-8428, FDW-8737), built over strict mocks: the acceptance refuses a tenant the caller may not change as the tracker does,
/// the run authority judges the run roles in whichever view is open, and every tenant each step recorded, started and judged in is kept.
/// </summary>
internal sealed class ManualTriggerRig
{
    /// <summary>The global tenant.</summary>
    public static readonly Guid Global = Guid.Parse("FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF");

    private static readonly Guid PipelineId = Guid.Parse("00000000-0000-0000-0000-0000000000c1");
    private static readonly Guid Person = Guid.Parse("00000000-0000-0000-0000-0000000000f1");

    private static readonly Dictionary<string, Guid> TenantsByName = new(StringComparer.Ordinal)
    {
        ["the global tenant"] = Global,
        ["tenant A"] = Guid.Parse("00000000-0000-0000-0000-0000000000a1"),
        ["tenant B"] = Guid.Parse("00000000-0000-0000-0000-0000000000b2"),
    };

    /// <summary>Initializes a new instance of the <see cref="ManualTriggerRig"/> class over the scenario's accessor.</summary>
    public ManualTriggerRig(RigAccessor accessor)
    {
        Accessor = accessor;
    }

    /// <summary>Gets the authentication context the trigger opens its views in.</summary>
    public RigAccessor Accessor { get; }

    /// <summary>Gets the tenant each record of a run was asked for, in order.</summary>
    public List<Guid?> Recorded { get; } = [];

    /// <summary>Gets each run the trigger started, in order.</summary>
    public List<PipelineStart> Started { get; } = [];

    /// <summary>Gets the view each judgment of the run roles ran in (FDW-8737): none for the caller's own context, else the tenant of the view opened around it.</summary>
    public List<Guid?> JudgedIn { get; } = [];

    /// <summary>Gets or sets how many times the server's choice was read.</summary>
    public int ChoiceReads { get; set; }

    /// <summary>Gets or sets how many times the pipeline's tenant was read.</summary>
    public int PipelineTenantReads { get; set; }

    /// <summary>Gets or sets what the server's choice of a manual run's tenant answers.</summary>
    public IGenericResult<IRunTenantChoice>? Choice { get; set; }

    /// <summary>Gets or sets what a read of the pipeline's tenant answers.</summary>
    public IGenericResult<Guid>? PipelinesTenant { get; set; }

    /// <summary>Gets or sets the one tenant the caller may record a run in, or none for a caller that reaches every tenant.</summary>
    public Guid? Reach { get; set; }

    /// <summary>Gets or sets a value indicating whether the pipeline is found.</summary>
    public bool PipelineFound { get; set; } = true;

    /// <summary>Gets or sets a tenant whose roles do not carry the run (its expansion of the run roles is refused), or none.</summary>
    public Guid? RefusingTenant { get; set; }

    /// <summary>The tenant of the given name.</summary>
    public static Guid Tenant(string name) => TenantsByName[name];

    /// <summary>A person: a token that states a sub that is an id and a tenant; the global claim only for a person acting in the global tenant.</summary>
    public static ClaimsPrincipal PersonIn(Guid tenant, bool globalClaim)
    {
        // The person holds the run role the requests state, as a person who may start the run does.
        List<Claim> claims =
            [new(ClaimDefinitions.sub.Name, Person.ToString()), new(ClaimDefinitions.tenantId.Name, tenant.ToString()), new(ClaimDefinitions.roles.Name, "analyst")];
        if (globalClaim)
        {
            claims.Add(new Claim(ClaimDefinitions.globalTenant.Name, "true"));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    /// <summary>What the scheduler's token is: a subject that is no id and no tenant.</summary>
    public static ClaimsPrincipal Scheduler() => new(new ClaimsIdentity(
        [new Claim(ClaimDefinitions.sub.Name, "rig-scheduler-service"), new Claim(ClaimDefinitions.roles.Name, "ServicePipelineRunner")], "Test"));

    /// <summary>A manual request to run the pipeline, relaying the tenant given or none.</summary>
    public static UnifiedTriggerRequest Manual(Guid? tenant) => new()
    {
        Name = "monthly-sales",
        TriggerSource = "Api",
        TenantId = tenant,
        RunRoles = ["analyst"],
    };

    /// <summary>The trigger over the scenario's choice, pipeline tenant, reach and refusing tenant as they stand.</summary>
    public PipelineTrigger Build()
    {
        var pipeline = StartablePipeline.Of(PipelineId, "monthly-sales");
        var configurations = new Mock<IPipelineConfigurationProvider>(MockBehavior.Strict);
        configurations
            .Setup(c => c.Get(pipeline.Name, It.IsAny<int>(), It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PipelineFound
                ? GenericResult<IPipelineImplementationConfiguration>.Success(pipeline)
                : GenericResult<IPipelineImplementationConfiguration>.Failure(new GenericMessage("no such pipeline")));
        var pipelines = new Mock<IEtlPipelineProvider>(MockBehavior.Strict);
        pipelines
            .Setup(p => p.Get(PipelineId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IEtlPipeline>.Success(new Mock<IEtlPipeline>().Object));

        var choices = new Mock<IManualTriggerTenants>(MockBehavior.Strict);
        choices
            .Setup(c => c.Current(It.IsAny<CancellationToken>()))
            .Callback(() => ChoiceReads++)
            .ReturnsAsync(Assert.IsAssignableFrom<IGenericResult<IRunTenantChoice>>(Choice));
        var tenants = new Mock<IPipelineTenants>(MockBehavior.Strict);
        tenants
            .Setup(t => t.Of(PipelineId, It.IsAny<CancellationToken>()))
            .Callback(() => PipelineTenantReads++)
            .ReturnsAsync(Assert.IsAssignableFrom<IGenericResult<Guid>>(PipelinesTenant));

        var runs = new Mock<IPipelineRuns>(MockBehavior.Strict);
        runs
            .Setup(r => r.Start(It.IsAny<PipelineStart>(), It.IsAny<CancellationToken>()))
            .Callback((PipelineStart start, CancellationToken _) => Started.Add(start))
            .ReturnsAsync((PipelineStart start, CancellationToken _) => GenericResult<Guid>.Success(start.Opened.ShouldNotBeNull().ExecutionId));

        return new PipelineTrigger(
            Acceptance(),
            pipelines.Object,
            configurations.Object,
            Accessor,
            runs.Object,
            new Mock<IPipelineRunHolds>(MockBehavior.Strict).Object,
            new Mock<IPipelineStatusBroadcaster>().Object,
            new PipelineRunAuthority(
                Grants(),
                new Mock<IDataSetConfigurationProvider>(MockBehavior.Strict).Object,
                new Mock<IConnectionConfigurationProvider>(MockBehavior.Strict).Object,
                new Mock<IDataStoreProvider>(MockBehavior.Strict).Object,
                new Mock<IUnrecordedContainerJudgment>(MockBehavior.Strict).Object,
                new Mock<IDataSetNestingCheck>(MockBehavior.Strict).Object,
                new Mock<IDataStoreRunWrites>(MockBehavior.Strict).Object,
                AnyTenant(),
                new AuthenticationContextAccessor()),
            new Mock<IScheduleRunAs>(MockBehavior.Strict).Object,
            choices.Object,
            tenants.Object,
            NullLogger.Instance);
    }

    /// <inheritdoc />
    // Reads the tenant a person's run acts in (FDW-8754): the judgment makes the person's run identity there, whichever tenant it is.
    private static ITenantProvider AnyTenant()
    {
        var tenants = new Mock<ITenantProvider>(MockBehavior.Strict);
        tenants.Setup(t => t.Get(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<ITenant>.Success(Mock.Of<ITenant>()));
        return tenants.Object;
    }

    private static IGenericResult<PipelineRunAccepted> Refused(string code)
        => GenericResult<PipelineRunAccepted>.Failure(Mock.Of<IGenericMessage>(m => m.Message == "refused" && m.Code == code));

    // Refuses a run with no tenant, or one the caller may not change, as the tracker does.
    private IPipelineRunAcceptance Acceptance()
    {
        var acceptance = new Mock<IPipelineRunAcceptance>(MockBehavior.Strict);
        acceptance
            .Setup(a => a.Accept(It.IsAny<PipelineRunToAccept>(), It.IsAny<CancellationToken>()))
            .Returns((PipelineRunToAccept run, CancellationToken _) =>
            {
                Recorded.Add(run.Request.TenantId);
                if (run.Request.TenantId is not { } stated)
                {
                    return Task.FromResult(Refused("OPERATIONS-21004"));
                }

                return Task.FromResult(Reach is { } only && only != stated
                    ? Refused("OPERATIONS-21006")
                    : GenericResult<PipelineRunAccepted>.Success(new PipelineRunAccepted(run.Request.ExecutionId, run.Request.AsStored(run.RunMode, true), null)));
            });
        return acceptance.Object;
    }

    private IRoleGrants Grants()
    {
        var grants = new Mock<IRoleGrants>(MockBehavior.Strict);
        grants
            .Setup(g => g.Get(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                var viewTenant = Accessor.Current is TenantRunAuthenticationContext view ? view.ActiveTenantId : null;
                JudgedIn.Add(viewTenant);
                return viewTenant is { } judged && judged == RefusingTenant
                    ? GenericResult<IReadOnlyCollection<string>>.Failure(new GenericMessage("role 'analyst' is not defined in this tenant"))
                    : GenericResult<IReadOnlyCollection<string>>.Success([]);
            });
        return grants.Object;
    }
}
