using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Operations.Execution;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Authorization.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Etl;
using Fdw.Services.Etl.Abstractions;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Etl.Execution;
using Fdw.Services.Etl.JobTriggerSources;
using Fdw.Services.Etl.Graphs;
using Fdw.Services.Etl.Logging;
using Fdw.Services.Etl.Pipelines.Loads;
using Fdw.Services.Pipelines.Abstractions;
using Fdw.Services.Pipelines.Abstractions.Runs;
using Fdw.Services.Pipelines.Notifications;
using Fdw.Services.Pipelines.Runs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using FdwReferenceEtlJobs.Endpoints.Logging;
using Fdw.Services.Pipelines;
using Fdw.Services.Hosts.Abstractions;

namespace FdwReferenceEtlJobs.Endpoints;

/// <summary>
/// Starts one run of a stored pipeline (FDW-1884: moved out of the unified trigger endpoint so a webhook trigger starts a run by the
/// same code): resolves the pipeline, resolves the parameter values and judges the run roles for what the pipeline reaches, and only
/// then records the run and queues it (FDW-6520): a start refused for what its caller gave leaves no record.
/// </summary>
/// <remarks>
/// Why the caller is a parameter and not read from the request: a person's call carries their own claims, whose tenant wins over the
/// request's; a call with no person behind it (the scheduler, a webhook) carries none, and then the tenant the request relays is the
/// one the run acts in, judged as a scheduled run is. Not registered in the container: the two endpoints that start runs build it from
/// the services they are given. Public because reference implementations get no InternalsVisibleTo and the test project reaches it.
/// </remarks>
public sealed class PipelineTrigger
{
    private readonly IPipelineRunAcceptance _acceptance;
    private readonly IEtlPipelineProvider _pipelineProvider;
    private readonly IPipelineConfigurationProvider _pipelineConfigurations;
    private readonly IAuthenticationContextAccessor _accessor;
    private readonly IPipelineRuns _runs;
    private readonly IPipelineRunHolds _holds;
    private readonly IPipelineStatusBroadcaster _broadcaster;
    private readonly PipelineRunAuthority _runAuthority;
    private readonly TriggerActingPerson _actingPerson;
    private readonly IManualTriggerTenants _manualTriggerTenants;
    private readonly IPipelineTenants _pipelineTenants;
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="PipelineTrigger"/> class.</summary>
    /// <param name="acceptance">Stores accepted runs (FDW-10331).</param>
    /// <param name="pipelineProvider">Builds the pipeline, to prove it can be built.</param>
    /// <param name="pipelineConfigurations">Reads the pipeline.</param>
    /// <param name="accessor">The ambient caller, swapped for the relayed tenant's while the pipeline is resolved.</param>
    /// <param name="runs">The pipeline layer's run contract, which hands the run to the runner of its pipeline's kind (FDW-6131).</param>
    /// <param name="holds">Keeps the request of a run that waits for approval.</param>
    /// <param name="broadcaster">Announces the run to subscribers.</param>
    /// <param name="runAuthority">Judges the run roles for what the pipeline reaches.</param>
    /// <param name="scheduleRunAs">Says who a schedule's fire acts as: the person the schedule's stored grant names (FDW-6144).</param>
    /// <param name="manualTriggerTenants">Says which tenant a person's manual trigger records its run in: the person's own or the pipeline's (FDW-8428).</param>
    /// <param name="pipelineTenants">Reads the tenant a pipeline belongs to, for the choice that records a run there (FDW-8428).</param>
    /// <param name="logger">The logger.</param>
    public PipelineTrigger(
        IPipelineRunAcceptance acceptance,
        IEtlPipelineProvider pipelineProvider,
        IPipelineConfigurationProvider pipelineConfigurations,
        IAuthenticationContextAccessor accessor,
        IPipelineRuns runs,
        IPipelineRunHolds holds,
        IPipelineStatusBroadcaster broadcaster,
        PipelineRunAuthority runAuthority,
        IScheduleRunAs scheduleRunAs,
        IManualTriggerTenants manualTriggerTenants,
        IPipelineTenants pipelineTenants,
        ILogger logger)
    {
        _acceptance = acceptance;
        _pipelineProvider = pipelineProvider;
        _pipelineConfigurations = pipelineConfigurations;
        _accessor = accessor;
        _runs = runs;
        _holds = holds;
        _broadcaster = broadcaster;
        _runAuthority = runAuthority;
        _actingPerson = new TriggerActingPerson(scheduleRunAs);
        _manualTriggerTenants = manualTriggerTenants;
        _pipelineTenants = pipelineTenants;
        _logger = logger;
    }

    /// <summary>Starts a pipeline run.</summary>
    /// <param name="req">What to start: the pipeline by id or name, the trigger source, the tenant to relay, the parameters, the run roles.</param>
    /// <param name="caller">The principal of the call; one with no tenant makes the run act in the tenant the request relays.</param>
    /// <param name="webhook">The name of the webhook trigger that was called, recorded on the run; null for a run no webhook started.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The run and its status, or the refusal.</returns>
    public async Task<IGenericResult<UnifiedTriggerResponse>> Trigger(UnifiedTriggerRequest req, ClaimsPrincipal caller, string? webhook, CancellationToken ct)
    {
        // Why no defaults (FDW-899): a pipeline is named -- by exactly one of its id or its name (FDW-1088) -- and
        // what caused the run is recorded on the execution; neither is guessed. This method is also reached without
        // the request validators, so it refuses them itself.
        var byName = !string.IsNullOrWhiteSpace(req.Name);
        if (byName == req.Id.HasValue)
            return GenericResult<UnifiedTriggerResponse>.Failure(EtlServerLog.PipelineNameRequiredForTrigger(_logger));

        if (string.IsNullOrWhiteSpace(req.TriggerSource))
            return GenericResult<UnifiedTriggerResponse>.Failure(EtlServerLog.TriggerSourceMissing(_logger, req.Name, req.Id));

        // What the run is called until the pipeline is resolved: its name, or its id when it was named by id.
        var pipelineName = byName ? req.Name! : req.Id!.Value.ToString("D", CultureInfo.InvariantCulture);

        // The caller's own tenant, or the requested one for a caller whose token carries none (TriggerTenant states the rule).
        var callerTenant = new ClaimsPrincipalAuthenticationContext(caller).ActiveTenantId;
        var tenantId = TriggerTenant.For(caller, req.TenantId);

        // A service caller with no tenant of its own reads and writes as the tenant it relays, for everything below (FDW-7410).
        using var view = RelayedView(callerTenant, tenantId);

        // A retry of a scheduled fire answers the run the first call started (FDW-4317).
        var fire = FireKeyOf(req, tenantId, pipelineName);
        if (fire.IsFailure)
            return fire.ToNewResult<UnifiedTriggerResponse>();
        if (fire.Value is { } asked)
        {
            var earlier = await _acceptance.EarlierRun(asked, ct).ConfigureAwait(false);
            if (earlier.IsFailure)
                return earlier.ToNewResult<UnifiedTriggerResponse>();
            if (earlier.Value is { } started)
                return AlreadyTriggered(started);
        }

        var resolution = await ResolvePipeline(byName ? req.Name : null, byName ? null : req.Id, ct).ConfigureAwait(false);

        // Why the run is named after the pipeline once it is found: a run is listed under its pipeline by that name, and a run started by id
        // (a schedule, a webhook) is named like every other. Only a pipeline that cannot be found keeps the id it was asked for.
        if (resolution.Name is { } resolvedName)
            pipelineName = resolvedName;

        // A person's manual trigger takes the tenant from the server setting, any other call from what it relays (FDW-8428).
        var recorded = await TenantOfTheRun(caller, tenantId, resolution, pipelineName, ct).ConfigureAwait(false);
        if (recorded.IsFailure)
            return recorded.ToNewResult<UnifiedTriggerResponse>();

        var runTenant = recorded.Value;

        // Judged before anything is stored, so a corrected retry is judged anew (FDW-6520). The judgment, the row and the start use the same person and tenant (FDW-8673, FDW-8737).
        var acting = await _actingPerson.Of(new ClaimsPrincipalAuthenticationContext(caller), req, pipelineName, resolution.Id, runTenant, null, ct).ConfigureAwait(false);
        var judgment = acting.IsFailure
            ? new Judgment(null, acting)
            : await Judge(req, caller, resolution, new RunActor(runTenant, acting.Value.PersonId), callerTenant, ct).ConfigureAwait(false);
        if (judgment.Refusal is { } refusal)
        {
            // No record exists for this start, so this line is how an operator finds a refused scheduled fire (FDW-6520).
            EtlServerLog.PipelineStartRefused(_logger, pipelineName, req.TriggerSource!, refusal.FailureReason().Code, refusal.FailureReason().Message);
            return refusal.ToNewResult<UnifiedTriggerResponse>();
        }

        // A run is recorded as a run of its pipeline (FDW-9505): its item states the pipeline's Id, so a pipeline that was not found has no run to record. It is
        // refused here, before anything is recorded, as a start refused for what the caller gave is (FDW-6520); it used to be recorded and closed as not found.
        // A resolution with an Id always holds its graph, and a judgment that refused nothing always holds its values (Judge answers neither only for a
        // pipeline that was not found), so this is the one place a start is refused as not found. A scheduled fire of a missing pipeline is closed Failed
        // with this refusal's code by the scheduler, from the answer.
        if (resolution.Id is not { } runPipelineId || resolution.Graph is not { } graph || judgment.Values is not { } judgedValues)
            return GenericResult<UnifiedTriggerResponse>.Failure(EtlServerLog.PipelineNotFoundForTrigger(_logger, pipelineName, resolution.NotFoundReason));

        // A run held for approval is released as the person who asked for it (FDW-6137).
        var run = new PipelineRunToAccept
        {
            Request = RunRequest(req, Guid.CreateVersion7(), runPipelineId, pipelineName, runTenant, judgedValues, acting.Value.PersonId),
            RunMode = RunModeOf(graph),
            ItemName = $"{pipelineName}_{DateTimeOffset.UtcNow:yyyyMMddHHmmss}",
            Facts = TriggerFacts(pipelineName, req.TestRowsPerSource, webhook),
            CorrelationId = Guid.NewGuid().ToString(),
            ParentExecutionId = req.ParentExecutionId,

            // A value is recorded only for a parameter whose author opted in (FDW-1756, FDW-1975).
            GivenParameters = RunParameterEntries.EventData(
                resolution.Declared, judgedValues, PipelineRunParameterValues.Defaulted(resolution.Declared, SuppliedValues(req).Select(supplied => supplied.Key))),

            WaitsForApproval = graph.RequireApprovalToRun,
            Key = fire.Value,
        };
        return await AcceptAndStart(run, graph, acting.Value, ct).ConfigureAwait(false);
    }

    private async Task<IGenericResult<UnifiedTriggerResponse>> AcceptAndStart(PipelineRunToAccept run, GraphPipelineConfiguration graph, ActingPerson acting, CancellationToken ct)
    {
        var pipelineName = run.Request.PipelineName;
        var stored = await _acceptance.Accept(run, ct).ConfigureAwait(false);
        if (stored.IsFailure || stored.Value is null)
        {
            // Why the refusal stays the cause (FDW-7989): its code says whose mistake it is, and the answer's status is read from it. A
            // request with no tenant or the empty one (OPERATIONS-21004, 21007) or a tenant the caller may not act in (21006) is the caller's: 400.
            // Wrapped as this route's own failure, every one was answered 500.
            return GenericResult.Caused(stored,
                EtlServerLog.ExecutionRecordCreateFailed(_logger,
                    new InvalidOperationException(EtlServerLog.GetError(stored, _logger)),
                    pipelineName,
                    EtlServerLog.GetError(stored, _logger))).ToNewResult<UnifiedTriggerResponse>();
        }

        using var accepted = stored.Value;

        if (accepted.Request is not { } request)
            return AlreadyTriggered(accepted.ExecutionId);

        return run.WaitsForApproval
            ? await HoldForApproval(request, graph, ct).ConfigureAwait(false)
            : await Start(request, graph, acting).ConfigureAwait(false);
    }

    // The tenant the run is recorded in. A call with no person behind it (the scheduler, a webhook) records the tenant it relays, as before. A person's manual
    // trigger records what the server setting chooses (FDW-8428): the tenant its token states (or, for a token that states none, the one the request names), or the
    // tenant the pipeline belongs to, read only when the choice needs it. Nothing stands in for a tenant that could not be read, and a pipeline that was not found has
    // no tenant to record the run in under the pipeline's choice, so it is refused as not found and nothing is recorded. The tracker still refuses a tenant the caller
    // may not change, so no choice gives a person more reach.
    private async Task<IGenericResult<Guid?>> TenantOfTheRun(
        ClaimsPrincipal caller, Guid? tenantId, Resolution resolution, string pipelineName, CancellationToken ct)
    {
        if (RunPerson.Of(new ClaimsPrincipalAuthenticationContext(caller)) is null)
            return GenericResult<Guid?>.Success(tenantId);

        var choice = await _manualTriggerTenants.Current(ct).ConfigureAwait(false);
        if (choice.IsFailure)
            return choice.ToNewResult<Guid?>();

        if (!choice.Value!.NeedsPipelinesTenant)
            return GenericResult<Guid?>.Success(choice.Value.TenantOf(tenantId, null));

        if (resolution.Id is not { } pipelineId)
            return GenericResult<Guid?>.Failure(EtlServerLog.PipelineNotFoundForTrigger(_logger, pipelineName, resolution.NotFoundReason));

        var pipelinesTenant = await _pipelineTenants.Of(pipelineId, ct).ConfigureAwait(false);
        return pipelinesTenant.IsFailure
            ? pipelinesTenant.ToNewResult<Guid?>()
            : GenericResult<Guid?>.Success(choice.Value.TenantOf(tenantId, pipelinesTenant.Value));
    }

    // The view of the tenant the request relays, for a caller whose token carries none; no view (the caller looks in its own tenant) for one that does.
    private RelayedTenantView RelayedView(Guid? callerTenant, Guid? tenantId) => new(_accessor, callerTenant is null ? tenantId : null);

    private static IGenericResult<UnifiedTriggerResponse> AlreadyTriggered(Guid executionId) =>
        GenericResult<UnifiedTriggerResponse>.Success(
            new UnifiedTriggerResponse { ExecutionId = executionId, Status = "AlreadyTriggered", Reason = "A trigger with this key already started this run" });

    private IGenericResult<PipelineFireKey?> FireKeyOf(UnifiedTriggerRequest req, Guid? tenantId, string pipelineName)
    {
        var source = JobTriggerSourceTypes.ByName(req.TriggerSource!);
        var requires = source != JobTriggerSourceTypes.NotFound && source.RequiresTriggerKey;
        if (string.IsNullOrWhiteSpace(req.TriggerKey))
        {
            return requires
                ? GenericResult<PipelineFireKey?>.Failure(PipelineTriggerKeyLog.KeyRequired(_logger, req.TriggerSource!, pipelineName))
                : GenericResult<PipelineFireKey?>.Success(null);
        }

        if (!requires)
            return GenericResult<PipelineFireKey?>.Failure(PipelineTriggerKeyLog.KeyNotAllowed(_logger, req.TriggerSource!, pipelineName));

        if (tenantId is not { } tenant)
            return GenericResult<PipelineFireKey?>.Success(null);

        return req.TriggerKeyFireTime is { } fireTime
            ? GenericResult<PipelineFireKey?>.Success(new PipelineFireKey(tenant, req.TriggerKey, fireTime))
            : GenericResult<PipelineFireKey?>.Failure(PipelineTriggerKeyLog.FireTimeMissing(_logger, req.TriggerKey, pipelineName));
    }

    private static string? RunModeOf(GraphPipelineConfiguration graph)
    {
        var type = PipelineTypes.ByName(graph.Implementation);
        return ReferenceEquals(type, PipelineTypes.NotFound) ? null : type.RunModeName;
    }

    // Without the caller's token: a caller that goes away must not stop a start half way.
    private async Task<IGenericResult<UnifiedTriggerResponse>> Start(PipelineExecutionRequest request, GraphPipelineConfiguration graph, ActingPerson acting)
    {
        if (request.TenantId is not { } runTenant)
        {
            var noTenant = GenericResult.Failure(EtlServerLog.StartWithoutTenant(_logger, request.PipelineName, request.ExecutionId));
            return await TakeBack(request, "PipelineRunRefused", noTenant.CurrentMessage, noTenant.ToNewResult<UnifiedTriggerResponse>()).ConfigureAwait(false);
        }

        EtlServerLog.PipelineExecutionQueued(_logger, request.PipelineName, request.ExecutionId);
        await _broadcaster.BroadcastRunStatus(graph, request.ExecutionId, "Triggered", cancellationToken: CancellationToken.None).ConfigureAwait(false);

        var started = await _runs.Start(acting.FromGrant ? PipelineStarts.Granted(request, runTenant) : PipelineStarts.Of(request, runTenant), CancellationToken.None).ConfigureAwait(false);
        if (started.IsFailure)
        {
            return QueuedPipelineRunner.IsQueueRefusal(started, out var refused)
                ? await TakeBack(request, refused.Code, refused.Reason, Busy(request, refused)).ConfigureAwait(false)
                : await TakeBack(request, "PipelineRunRefused", started.CurrentMessage, started.ToNewResult<UnifiedTriggerResponse>()).ConfigureAwait(false);
        }

        EtlLog.ExecutionEnqueued(_logger, request.PipelineName, request.ExecutionId);
        return Queued(request.ExecutionId);
    }

    private static IGenericResult<UnifiedTriggerResponse> Queued(Guid executionId) =>
        GenericResult<UnifiedTriggerResponse>.Success(new UnifiedTriggerResponse { ExecutionId = executionId, Status = "Queued" });

    // A run that could not be taken back will still run, so its caller is told it is queued.
    private async Task<IGenericResult<UnifiedTriggerResponse>> TakeBack(
        PipelineExecutionRequest request, string code, string? reason, IGenericResult<UnifiedTriggerResponse> refusal)
    {
        var takenBack = await _acceptance.Refuse(request.ExecutionId, code, reason, CancellationToken.None).ConfigureAwait(false);
        if (takenBack.IsSuccess)
            return refusal;

        EtlServerLog.ExecutionCompleteFailed(_logger, request.ExecutionId, request.PipelineName, takenBack.CurrentMessage);
        return Queued(request.ExecutionId);
    }

    private IGenericResult<UnifiedTriggerResponse> Busy(PipelineExecutionRequest request, PipelineEnqueueResult refused)
    {
        var full = string.Equals(refused.Code, PipelineEnqueueResult.QueueFullCode, StringComparison.Ordinal);
        if (full)
            EtlLog.ExecutionQueueFull(_logger, request.PipelineName);

        return GenericResult<UnifiedTriggerResponse>.Success(
            new UnifiedTriggerResponse { ExecutionId = request.ExecutionId, Status = full ? "QueueFull" : "ServerBusy", Reason = refused.Reason });
    }

    // What the worker needs to run it: the pipeline the trigger resolved, the roles it acts with and the values it was given.
    private static PipelineExecutionRequest RunRequest(
        UnifiedTriggerRequest req, Guid executionId, Guid pipelineId, string pipelineName, Guid? tenantId, IReadOnlyDictionary<string, object?> values,
        Guid? personId) => new()
    {
        ExecutionId = executionId,
        PipelineId = pipelineId,
        PipelineName = pipelineName,
        TriggerSource = req.TriggerSource!,
        RunRoles = RunRoleSelection.Chosen(req.RunRoles),
        TenantId = tenantId,
        Parameters = values,
        TestRowsPerSource = req.TestRowsPerSource,
        ScheduleName = req.ScheduleName,
        ScheduleId = req.ScheduleId,
        TimeoutSeconds = req.TimeoutSeconds,
        PersonId = personId
    };

    private async Task<IGenericResult<UnifiedTriggerResponse>> HoldForApproval(PipelineExecutionRequest request, IPipelineImplementationConfiguration pipeline, CancellationToken ct)
    {
        _ = _holds.Hold(request);
        EtlServerLog.PipelineHeldForApproval(_logger, request.ExecutionId, request.PipelineName);
        await _broadcaster.BroadcastRunStatus(pipeline, request.ExecutionId, "AwaitingApproval", cancellationToken: ct).ConfigureAwait(false);
        return GenericResult<UnifiedTriggerResponse>.Success(new UnifiedTriggerResponse { ExecutionId = request.ExecutionId, Status = "AwaitingApproval" });
    }

    // The facts the job records about its trigger: the pipeline, and the cap on rows per source when it was started as a test run (FDW-1730).
    // A run started without a cap records no cap, so a real run is told from a test by the cap's absence and nothing is invented for it.
    private static Dictionary<string, object?> TriggerFacts(string pipelineName, int? testRowsPerSource, string? webhook)
    {
        var facts = new Dictionary<string, object?> { ["PipelineName"] = pipelineName };
        if (testRowsPerSource is { } cap)
        {
            facts["TestRowsPerSource"] = cap;
        }

        // A run a webhook started names the webhook (FDW-1884); a run nobody called a webhook for records none.
        if (webhook is not null)
        {
            facts["WebhookName"] = webhook;
        }

        return facts;
    }

    // The pipeline, resolved by the id or the name it was named by and built in the view the trigger is entitled
    // to: its caller's own, or the relayed tenant's for a service caller with none. A schedule relays the id
    // (FDW-1088), so it resolves exactly the pipeline it stores, never another tenant's of the same name.
    private async Task<Resolution> ResolvePipeline(
        string? pipelineName, Guid? pipelineId, CancellationToken ct)
    {
        var configuration = pipelineId is { } id
            ? await _pipelineConfigurations.Get(id, Fdw.Services.Abstractions.ConfigurationLevels.WholeAggregate, Fdw.Services.Abstractions.ConfigurationReadOptions.WithoutFilledMembers, ct).ConfigureAwait(false)
            : await _pipelineConfigurations.Get(pipelineName!, Fdw.Services.Abstractions.ConfigurationLevels.WholeAggregate, Fdw.Services.Abstractions.ConfigurationReadOptions.WithoutFilledMembers, ct).ConfigureAwait(false);
        if (!configuration.IsSuccess || configuration.Value is null)
            return new Resolution(null, null, configuration.CurrentMessage, null, null);

        // Why whole and a graph: what a run reaches is what its components and stages use (FDW-1891), which only a pipeline read whole
        // holds; the graph is the one pipeline implementation, so any other has no reading of its reach and is refused, not guessed at.
        if (configuration.Value is not GraphPipelineConfiguration graph)
            return new Resolution(null, null, $"pipeline '{configuration.Value.Name}' is not a graph pipeline, so what it reaches cannot be read", null, null);

        // An abstract pipeline (FDW-8724) has no steps, so there is no executable pipeline to build and none is needed: the start is refused by name. It is resolved by its
        // configuration and the judgment refuses it through the one shared check (asked here with no logger, since the judgment logs the refusal). Fetching the executable
        // of a graph with no components only constructs it (the flow is built at Execute), so this is not what keeps it from being "not found"; it keeps an abstract
        // pipeline's start independent of what building an executable pipeline needs.
        if (AbstractPipelineStart.Refusal(graph, NullLogger.Instance) is null)
        {
            var pipeline = await _pipelineProvider.Get(configuration.Value.Id, ct).ConfigureAwait(false);
            if (!pipeline.IsSuccess || pipeline.Value is null)
                return new Resolution(null, null, pipeline.CurrentMessage, null, null);
            pipeline.Value.Dispose();
        }

        var declared = (configuration.Value as IDeclaresRunParameters)?.DeclaredRunParameters;
        return new Resolution(configuration.Value.Id, configuration.Value.Name, null, declared, graph);
    }

    // What resolving a pipeline found: its id, name, the parameters it declares and the graph read whole; or why it could not be found.
    private readonly record struct Resolution(
        Guid? Id, string? Name, string? NotFoundReason, IReadOnlyList<IPipelineRunParameter>? Declared, GraphPipelineConfiguration? Graph);

    // What the trigger judged of the request before recording the run: the run parameter values, or why the start is refused. A pipeline that
    // could not be found has neither, and is closed as not found where the record is made.
    private readonly record struct Judgment(IReadOnlyDictionary<string, object?>? Values, IGenericResult? Refusal);

    // The values a run is given are judged against what the pipeline declares: an undeclared name, a missing required parameter and a value its
    // declared type cannot parse are refused with the parameter named. They come before the roles are judged because what the run reaches can
    // depend on them (FDW-1891): a source may name its data set by a parameter. What the run reaches is read from the pipeline's components
    // rendered with those values exactly as the run builds them. The roles the run acts with are the run's own (FDW-1161), judged now for
    // everything the pipeline reaches: a caller names roles it holds; a schedule's firing, which has no person behind it, relays the roles its
    // schedule recorded.
    private async Task<Judgment> Judge(
        UnifiedTriggerRequest req, ClaimsPrincipal caller, Resolution resolution, RunActor actor, Guid? callerTenant, CancellationToken ct)
    {
        if (resolution.Id is null || resolution.Graph is not { } graph)
            return new Judgment(null, null);

        // An abstract pipeline (FDW-8724) is the caller's mistake to start, so it is refused here, before the run is recorded, by the check PipelineRuns.Start asks too.
        if (AbstractPipelineStart.Refusal(graph, _logger) is { } abstractStart)
            return new Judgment(null, abstractStart);

        var values = PipelineRunParameterValues.Resolve(resolution.Declared, SuppliedValues(req), _logger);
        if (values.IsFailure || values.Value is null)
            return new Judgment(null, values);

        var reach = PipelineReach.Of(graph, values.Value, _logger);
        if (reach.IsFailure || reach.Value is null)
            return new Judgment(null, reach);

        var authorized = await AuthorizeRun(req, caller, reach.Value, actor, callerTenant, ct).ConfigureAwait(false);
        return authorized.IsFailure ? new Judgment(null, authorized) : new Judgment(values.Value, null);
    }

    // The roles judged for what the pipeline reaches, in the run's tenant, so what is visible to the judgment is what will be visible to the run. A relayed start
    // (a service caller with no tenant of its own) is judged as the tenant it relays, and as the person a schedule's run-as grant states (FDW-8673); one that
    // relays no tenant cannot be judged. A person's start is judged as that person in the run's tenant (FDW-8737): their own tenant under the shipped choice,
    // with no view opened; the pipeline's under the Pipeline choice, read through a view of that tenant, as a relayed start is.
    private async Task<IGenericResult> AuthorizeRun(
        UnifiedTriggerRequest req, ClaimsPrincipal caller, PipelineReach reach, RunActor actor, Guid? callerTenant, CancellationToken ct)
    {
        if (actor.TenantId is not { } runTenant)
            return GenericResult.Failure(EtlServerLog.RelayedStartStatesNoTenant(_logger, reach.PipelineName));

        if (callerTenant is null)
            return await _runAuthority.AuthorizeScheduled(reach, RunRoleSelection.Chosen(req.RunRoles), runTenant, actor.PersonId, _logger, ct).ConfigureAwait(false);

        using var view = new RelayedTenantView(_accessor, runTenant == callerTenant ? null : runTenant);
        return await _runAuthority.AuthorizeIn(
            new ClaimsPrincipalAuthenticationContext(caller), reach, RunRoleSelection.Chosen(req.RunRoles), runTenant, _logger, ct).ConfigureAwait(false);
    }

    private static List<KeyValuePair<string, string>> SuppliedValues(UnifiedTriggerRequest req) =>
        req.Parameters is null ? [] : [.. req.Parameters.Select(p => new KeyValuePair<string, string>(p.Name, p.Value))];
}
