using Fdw.Services.Abstractions;
using System.Security.Claims;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Operations.Execution;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Authorization.Abstractions;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Etl.Abstractions;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Etl.Execution;
using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Etl.Graphs;
using Fdw.Services.Pipelines.Abstractions;
using Fdw.Services.Pipelines.Abstractions.Runs;
using Fdw.Services.Pipelines.Notifications;
using FdwReferenceEtlJobs.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// A start refused for what the caller gave (run roles that are none, a required run parameter left out) is refused before the run is
/// recorded (FDW-6520): no execution item, so no Failed item with an Error line on the host and no metrics row that says Scheduled while
/// the item says Failed. The acceptance mocks here are strict, so a call to store a run fails the test.
/// </summary>
public sealed class PipelineTriggerRefusalTests
{
    private static readonly Guid Tenant = Guid.Parse("00000000-0000-0000-0000-0000000000b1");
    private static readonly Guid PipelineId = Guid.Parse("00000000-0000-0000-0000-0000000000c1");

    private sealed class Accessor : IAuthenticationContextAccessor
    {
        public IAuthenticationContext? Current { get; set; }
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<(LogLevel Level, string Text)> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Lines.Add((logLevel, formatter(state, exception)));
    }

    // buildable false: the provider fails for the graph. An abstract pipeline (FDW-8724) needs no executable pipeline, so its start must be refused by name whatever the provider answers.
    private static PipelineTrigger Build(GraphPipelineConfiguration pipeline, Mock<IPipelineRunAcceptance> acceptance, ILogger logger, bool buildable = true)
    {
        var configurations = new Mock<IPipelineConfigurationProvider>(MockBehavior.Strict);
        configurations
            .Setup(c => c.Get(pipeline.Name, It.IsAny<int>(), It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IPipelineImplementationConfiguration>.Success(pipeline));
        var built = new Mock<IEtlPipeline>();
        var pipelines = new Mock<IEtlPipelineProvider>(MockBehavior.Strict);
        pipelines
            .Setup(p => p.Get(pipeline.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(buildable
                ? GenericResult<IEtlPipeline>.Success(built.Object)
                : GenericResult<IEtlPipeline>.Failure(new Fdw.Messages.GenericMessage($"graph pipeline '{pipeline.Name}' has no components, so there is nothing to run")));
        return new PipelineTrigger(
            acceptance.Object,
            pipelines.Object,
            configurations.Object,
            new Accessor(),
            new Mock<IPipelineRuns>(MockBehavior.Strict).Object,
            new Mock<IPipelineRunHolds>(MockBehavior.Strict).Object,
            new Mock<IPipelineStatusBroadcaster>(MockBehavior.Strict).Object,
            new PipelineRunAuthority(
                new Mock<IRoleGrants>(MockBehavior.Strict).Object,
                new Mock<IDataSetConfigurationProvider>(MockBehavior.Strict).Object,
                new Mock<IConnectionConfigurationProvider>(MockBehavior.Strict).Object,
                new Mock<IDataStoreProvider>(MockBehavior.Strict).Object,
                new Mock<IUnrecordedContainerJudgment>(MockBehavior.Strict).Object,
                new Mock<IDataSetNestingCheck>(MockBehavior.Strict).Object,
                new Mock<IDataStoreRunWrites>(MockBehavior.Strict).Object,
                new Mock<ITenantProvider>(MockBehavior.Strict).Object,
                new AuthenticationContextAccessor()),
            new Mock<IScheduleRunAs>(MockBehavior.Strict).Object,
            new Mock<IManualTriggerTenants>(MockBehavior.Strict).Object,
            new Mock<IPipelineTenants>(MockBehavior.Strict).Object,
            logger);
    }

    private static GraphPipelineConfiguration Pipeline(params PipelineParameterConfiguration[] parameters) => new()
    {
        Id = PipelineId,
        Name = "monthly-sales",
        Parameters = [.. parameters],
    };

    // A caller with no person behind it, as a schedule's fire is: the tenant the request relays is the one the run acts in.
    private static UnifiedTriggerRequest Request(params string[] runRoles) => new()
    {
        Name = "monthly-sales",
        TriggerSource = "Api",
        TenantId = Tenant,
        RunRoles = runRoles,
    };

    // A refused start leaves no run record, so an operator finds it in the log (FDW-6520): one line, at Warning and not Error, that names the
    // pipeline and the trigger source and states the refusal.
    private static void ShouldBeFoundInTheLogAtWarning(CapturingLogger log, bool noErrorEither)
    {
        log.Lines.ShouldContain(line => line.Level == LogLevel.Warning
            && line.Text.Contains("monthly-sales", StringComparison.Ordinal)
            && line.Text.Contains("start refused", StringComparison.Ordinal)
            && line.Text.Contains("Api", StringComparison.Ordinal));
        if (noErrorEither)
            log.Lines.ShouldNotContain(line => line.Level >= LogLevel.Error);
    }

    private static ClaimsPrincipal NoPerson() => new(new ClaimsIdentity());

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl.FDW8724")]
    public async Task AStartOfAnAbstractPipelineIsRefusedByNameBeforeAnyRunIsRecorded()
    {
        var abstractPipeline = Pipeline();
        abstractPipeline.Implementation = "Graph";
        abstractPipeline.IntendedFlows.Add(new PipelineIntendedFlowConfiguration { Direction = "Reads", TargetKind = "DataStore", DataStoreName = "Orders" });
        var acceptance = new Mock<IPipelineRunAcceptance>(MockBehavior.Strict);
        // The provider fails for it, and the start is still refused by name, not answered as a pipeline not found: the refusal does not wait on building an executable pipeline.
        var trigger = Build(abstractPipeline, acceptance, new CapturingLogger(), buildable: false);

        var answer = await trigger.Trigger(Request("etl-runner"), NoPerson(), null, TestContext.Current.CancellationToken);

        answer.IsFailure.ShouldBeTrue();
        answer.FirstFailureMessage().ShouldNotBeNull().Code.ShouldBe("PIPELINERUNS-20833");
        acceptance.VerifyNoOtherCalls();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task AStartThatNamesNoRunRoleIsRefusedAndRecordsNoRun()
    {
        var acceptance = new Mock<IPipelineRunAcceptance>(MockBehavior.Strict);
        var log = new CapturingLogger();
        var trigger = Build(Pipeline(), acceptance, log);

        var answer = await trigger.Trigger(Request(), NoPerson(), null, TestContext.Current.CancellationToken);

        answer.IsSuccess.ShouldBeFalse();
        acceptance.VerifyNoOtherCalls();
        // The refusal's own line, PipelineRunRefused, is written by FDW at its code's severity, which FDW-6520 lowers in FDW's tests.
        ShouldBeFoundInTheLogAtWarning(log, noErrorEither: false);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task AStartThatLeavesOutARequiredRunParameterIsRefusedAndRecordsNoRun()
    {
        var acceptance = new Mock<IPipelineRunAcceptance>(MockBehavior.Strict);
        var log = new CapturingLogger();
        var trigger = Build(Pipeline(new PipelineParameterConfiguration { Name = "Region", ParameterType = "String", IsRequired = true }), acceptance, log);

        var answer = await trigger.Trigger(Request("analyst"), NoPerson(), null, TestContext.Current.CancellationToken);

        answer.IsSuccess.ShouldBeFalse();
        answer.CurrentMessage.ShouldNotBeNull().ShouldContain("Region");
        acceptance.VerifyNoOtherCalls();
        ShouldBeFoundInTheLogAtWarning(log, noErrorEither: true);
    }
}
