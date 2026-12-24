using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Fdw.Operations.Abstractions.TypeCollections.Execution;
using Fdw.Results;
using Fdw.Services.Pipelines.Clients.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using FdwReferenceEtlJobs.Endpoints.Logging;
using FdwReferenceEtlJobs.Endpoints.Triggers;
using Fdw.Web.RestEndpoints.ErrorMapping;

namespace FdwReferenceEtlJobs.Endpoints;

/// <summary>
/// Request body for the unified trigger endpoint.
/// Resolve target by <see cref="Id"/> OR by (<see cref="Name"/> + optional <see cref="ParentPath"/>).
/// For globally-unique types (pipeline, project) <see cref="ParentPath"/> is ignored.
/// For non-globally-unique types (stage, step) <see cref="ParentPath"/> disambiguates.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class UnifiedTriggerRequest
{
    /// <summary>Gets or sets the logical identifier of the target. If set, name/parentPath are ignored.</summary>
    public Guid? Id { get; set; }

    /// <summary>Gets or sets the name of the target. Required when Id is not provided.</summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the parent path (e.g. "MyProject/Stage1") needed to disambiguate
    /// types that are not globally unique by name.
    /// </summary>
    public string? ParentPath { get; set; }

    /// <summary>Gets or sets what caused the run: a registered JobTriggerSourceTypes member. Required (FDW-899).</summary>
    public string? TriggerSource { get; set; }

    /// <summary>
    /// Gets or sets the key of one scheduled fire (FDW-4317): the schedule's Id and the time the fire was due, the same on every retry of that fire. Required when the trigger source
    /// requires it (Scheduled); a source that does not must send none. A repeat of a key answers the run the first call started.
    /// </summary>
    public string? TriggerKey { get; set; }

    /// <summary>Gets or sets the time the fire was due (FDW-4317), sent with <see cref="TriggerKey"/>; a fire older than the host remembers keys for is refused as expired.</summary>
    public DateTimeOffset? TriggerKeyFireTime { get; set; }

    /// <summary>
    /// Gets or sets the tenant relayed by the triggering caller (e.g. the scheduler, forwarding
    /// <c>ScheduleConfiguration.TenantId</c>). Only trusted when the caller's OWN authenticated tenant
    /// claim is absent — see <see cref="PipelineTrigger.Trigger"/>.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Gets or sets the run parameter values of a pipeline trigger (FDW-1110): each name must be a parameter the pipeline
    /// declares, each required parameter must be given, and each value is parsed by the declared type.
    /// </summary>
    public IList<PipelineParameterValue>? Parameters { get; set; }

    /// <summary>
    /// Gets or sets the roles a pipeline run acts with (FDW-1161), by name. Required for a pipeline: at least one, only roles the
    /// caller holds in the tenant it acts in, and the roles must be able to reach everything the pipeline reads and writes. A
    /// scheduled run relays the roles its schedule recorded.
    /// </summary>
    public IList<string>? RunRoles { get; set; }

    /// <summary>
    /// Gets or sets how many rows each source may read in a test run (FDW-1676). When set, the run is a test run: each source stops
    /// after this many rows, no destination is written and no step with an outside effect runs. When null, the run is a real run. Only a pipeline can be a test run.
    /// </summary>
    public int? TestRowsPerSource { get; set; }

    /// <summary>
    /// Gets or sets the name of the schedule that triggered the run (FDW-3805). The scheduler relays it with every fire; it names the run's schedule in its records and in the message of a run that
    /// timed out, and the waiting-run evaluations of that schedule apply to it. Null for a run no schedule started.
    /// </summary>
    public string? ScheduleName { get; set; }

    /// <summary>
    /// Gets or sets the Id of the schedule that triggered the run (FDW-3975). The scheduler relays it with every fire, beside the name: the evaluations attached to the schedule are found by it.
    /// Null for a run no schedule started.
    /// </summary>
    public Guid? ScheduleId { get; set; }

    /// <summary>
    /// Gets or sets the execution item the run is started under (FDW-9505): the scheduler states the item of the fire that started the run, so the run is
    /// recorded as its child. Null for a run nothing recorded started. The tracker refuses an item the caller does not reach, one in another tenant than the
    /// run's, and one that cannot hold a run.
    /// </summary>
    public Guid? ParentExecutionId { get; set; }

    /// <summary>
    /// Gets or sets how long the run may take once it starts running, in seconds (FDW-3805): the triggering schedule's stated timeout. When the time has passed the run is cancelled and ends with
    /// the result code TimedOut. Null states no time limit and the run has none. Positive when stated; only a pipeline run takes one.
    /// </summary>
    public int? TimeoutSeconds { get; set; }
}

/// <summary>
/// Response returned by the unified trigger endpoint (and by the deprecated alias).
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class UnifiedTriggerResponse
{
    /// <summary>Gets or sets the execution item ID for tracking progress.</summary>
    public Guid ExecutionId { get; set; }

    /// <summary>Gets or sets the initial status (e.g. "Queued", "AwaitingApproval", "QueueFull", "ServerBusy").</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Gets or sets why the run was not taken, when the status says the server is busy (FDW-3161): the evaluation on waiting runs that stops new runs; none otherwise.</summary>
    public string? Reason { get; set; }

    /// <summary>The HTTP status that answers this response: 503 when the server is busy (the queue is full or an evaluation stops new runs), otherwise 202.</summary>
    /// <returns>The status code.</returns>
    public int HttpStatus() =>
        string.Equals(Status, "QueueFull", StringComparison.Ordinal) || string.Equals(Status, "ServerBusy", StringComparison.Ordinal) ? 503 : 202;
}

/// <summary>
/// <c>POST /etl/trigger/{type}</c> — unified trigger for any registered execution item type.
///
/// <para>
/// <c>type</c> is resolved via <c>ExecutionItemTypes.ByName(type)</c>. This means any new type
/// registered as a <c>[TypeOption]</c> on <c>ExecutionItemTypes</c> is automatically supported
/// without changes to this endpoint. Current registered types: pipeline, project, stage, step, task,
/// job, workflow, test.
/// </para>
///
/// <para>
/// Approval gate: if the resolved effective policy has <c>RequireApprovalToRun=true</c>, the
/// execution item is created in <c>AwaitingApproval</c> state and NOT enqueued. The caller
/// receives <c>{ executionId, status: "AwaitingApproval" }</c> and must subsequently call
/// <c>POST /etl/executions/{id}/approve</c>.
/// </para>
///
/// <para>
/// Partial execution (stage/step): not supported in v1. Returns 501 with a clear error message.
/// </para>
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class UnifiedTriggerEndpoint : Endpoint<UnifiedTriggerRequest, UnifiedTriggerResponse>
{
    private readonly ILogger<UnifiedTriggerEndpoint> _logger;

    /// <summary>Initializes a new instance of the <see cref="UnifiedTriggerEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <remarks>Each item type's trigger takes the services it starts a run with from the request (FDW-9533), so the route holds none of them.</remarks>
    public UnifiedTriggerEndpoint(ILogger<UnifiedTriggerEndpoint> logger)
    {
        // Why NullLogger fallback: per FDW convention, ensures the endpoint remains functional
        // if DI does not wire up logging.
        _logger = logger ?? NullLogger<UnifiedTriggerEndpoint>.Instance;
    }

    public override void Configure()
    {
        Post("etl/trigger/{type}");
#if DEVELOP
        AllowAnonymous();
#else
        Policies("pipelines:execute");
#endif
        Summary(s =>
        {
            s.Summary = "Unified ETL trigger";
            s.Description = "Triggers execution of a pipeline, project, stage, step, or any registered execution type. " +
                             "Type is an open TypeCollection lookup — new types are supported without code changes. " +
                             "Body: { id?, name?, parentPath?, triggerSource? }. " +
                             "Requires id OR name (+parentPath for non-globally-unique types). " +
                             "When RequireApprovalToRun is true, returns status=AwaitingApproval.";
            s.ExampleRequest = new UnifiedTriggerRequest
            {
                Name = "NflDataProject",
                TriggerSource = "Api"
            };
        });
    }

    public override async Task HandleAsync(UnifiedTriggerRequest req, CancellationToken ct)
    {
        // Why "!": the route template is "etl/trigger/{type}" and FastEndpoints' Route<T> is required
        // by default, so a request that reaches this handler always carries the segment.
        var type = Route<string>("type")!;
        EtlServerLog.UnifiedTriggerRequestReceived(_logger, type, req.Name, req.Id);

        // Why: normalize to TitleCase before ByName lookup because ExecutionItemTypes names are
        // TitleCase ("Stage", "Pipeline") but URL route parameters arrive in lowercase ("stage",
        // "pipeline"). ByName() is case-sensitive (FrozenDictionary with Ordinal comparer).
        var normalizedType = type.Length > 0
            ? char.ToUpperInvariant(type[0]) + type[1..].ToLowerInvariant()
            : type;

        // Why: resolve via TypeCollection lookup rather than a switch. Any new [TypeOption]
        // registered on ExecutionItemTypes is automatically routed here without code changes.
        var itemType = ExecutionItemTypes.ByName(normalizedType);
        if (itemType == ExecutionItemTypes.NotFound)
        {
            EtlServerLog.UnknownTriggerType(_logger, type);
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(GenericResult.Failure(EtlServerLog.UnifiedTriggerUnknownTriggerType(_logger, type)), HttpContext)).ConfigureAwait(false);
            return;
        }

        // Why: validate that id OR name is present
        if (req.Id is null && string.IsNullOrWhiteSpace(req.Name))
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(GenericResult.Failure(EtlServerLog.UnifiedTriggerEitherIdOrNameMust(_logger)), HttpContext)).ConfigureAwait(false);
            return;
        }

        // Why a lookup and no comparison (FDW-9533): each item type that can be started has its trigger in ItemTriggers, which states the type it
        // starts and how; a type with none is NotFound. A new triggerable type is a new trigger option, and this route does not change.
        var trigger = ItemTriggers.ByItemTypeName(itemType.Name);
        if (ReferenceEquals(trigger, ItemTriggers.NotFound))
        {
            // Why: stage/step/task partial execution is not supported in v1. Return 501 per plan decision.
            // This response is intentional and documents the gap rather than silently failing.
            await Send.ResponseAsync(new UnifiedTriggerResponse
            {
                ExecutionId = Guid.Empty,
                Status = "NotImplemented"
            }, 501, ct).ConfigureAwait(false);
            return;
        }

        var result = await trigger.Trigger(req, new ItemTriggerContext(HttpContext.User, HttpContext.RequestServices, _logger), ct).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(result, HttpContext)).ConfigureAwait(false);
            return;
        }

        // Why: AwaitingApproval -> 202 with status field; QueueFull and ServerBusy -> 503
        var r = result.Value!;
        await Send.ResponseAsync(r, r.HttpStatus(), ct).ConfigureAwait(false);
    }
}
