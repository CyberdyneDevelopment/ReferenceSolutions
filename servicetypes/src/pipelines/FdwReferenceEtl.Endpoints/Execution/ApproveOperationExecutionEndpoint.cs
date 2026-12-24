using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Operations.Endpoints.Executions;
using Fdw.Results;
using FdwReferenceEtl.Endpoints.Execution.Logging;
using FdwReferenceEtlJobs.Endpoints.Triggers;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEtl.Endpoints.Execution;

/// <summary>
/// <c>POST /etl/executions/{Id}/approve</c>: lets a run that waits for approval start (FDW-1740). The run goes back to Scheduled and is
/// queued as the trigger would have queued it: a project run from the project name and trigger source its record holds, a pipeline run from
/// the request the trigger kept for it (FDW-1937). A pipeline run whose kept request is gone (the host restarted) is not queued; it goes
/// back to waiting and can be denied.
/// </summary>
[ExcludeFromCodeCoverage]
public class ApproveOperationExecutionEndpoint : ApproveExecutionEndpointBase
{
    private readonly ILogger<ApproveOperationExecutionEndpoint> _logger;

    /// <summary>Initializes a new instance of the <see cref="ApproveOperationExecutionEndpoint"/> class.</summary>
    /// <param name="tracker">Reads and moves the executions.</param>
    /// <param name="logger">The logger.</param>
    /// <remarks>The trigger of each kind of run takes the services it releases a run with from the request (FDW-9533), so the route holds none of them.</remarks>
    public ApproveOperationExecutionEndpoint(IExecutionTracker tracker, ILogger<ApproveOperationExecutionEndpoint> logger)
        : base(logger, tracker)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Why a lookup and no comparison (FDW-9533): the trigger that started a run states the item type it records the run as, and how a held run of it is
    /// released. A run of a type no trigger records is refused with ExecutionTypeHasNoTrigger (EXECUTION-20002).
    /// </remarks>
    protected override Task<IGenericResult> Release(IExecutionItem execution, CancellationToken ct) =>
        ItemTriggers.Release(execution, new ItemTriggerContext(HttpContext.User, HttpContext.RequestServices, _logger), ct);

    /// <inheritdoc />
    protected override void OnCallerUnknown(Guid id, string decision) => ExecutionLog.DecisionCallerUnknown(_logger, id, decision);

    /// <inheritdoc />
    protected override void OnDeciding(Guid id, string decision, string actor) => ExecutionLog.DecidingExecution(_logger, id, decision, actor);

    /// <inheritdoc />
    protected override void OnExecutionNotFound(Guid id) => ExecutionLog.ExecutionNotFound(_logger, id);

    /// <inheritdoc />
    protected override void OnNotAwaitingApproval(Guid id, string state) => ExecutionLog.ExecutionNotAwaitingApproval(_logger, id, state);

    /// <inheritdoc />
    protected override void OnDecisionRefused(Guid id, string? error) => ExecutionLog.ExecutionDecisionRefused(_logger, id, error);

    /// <inheritdoc />
    protected override void OnReleaseFailed(Guid id, string? error) => ExecutionLog.ExecutionReleaseFailed(_logger, id, error);

    /// <inheritdoc />
    protected override void OnReturnToWaitingFailed(Guid id, string? error) => ExecutionLog.ExecutionReturnToWaitingFailed(_logger, id, error);

    /// <inheritdoc />
    protected override void OnDecided(Guid id, string decision, string actor) => ExecutionLog.ExecutionDecided(_logger, id, decision, actor);
}
