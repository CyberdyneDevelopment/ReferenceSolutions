using Fdw.Services.Abstractions;
using System;
using System.Linq;
using System.Threading.Tasks;
using Fdw.Operations.Abstractions.Evaluations;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Operations.Abstractions.Policies;
using Fdw.Results;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Execution.Abstractions;
using Fdw.Services.Execution.Abstractions.OptionTypes;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using Quartz;
using Microsoft.Extensions.Logging;
using Fdw.Services.Authentication.Abstractions.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using FdwReferenceSchedulers.Quartz.Logging;
using ProcessStateKinds = Fdw.Services.Execution.Abstractions.OptionTypes.States;

namespace FdwReferenceSchedulers.Quartz.Services;

/// <summary>
/// Bridges Quartz's execution callback to <see cref="IGenericScheduledExecutionHandler"/> — Quartz
/// resolves this class per fire via its DI job factory (constructor injection), then calls
/// <see cref="Execute"/> for every trigger that names it. The fire is recorded by the framework's
/// <see cref="IScheduleFireRecorder"/> (FDW-9505): an execution item while it runs, and the schedule's history row when it ends.
/// </summary>
/// <remarks>
/// The target (DataStoreName/PathName/ScheduleContainerName) comes off the job's own
/// <see cref="IJobExecutionContext.JobDetail"/> data, put there by
/// <see cref="Translators.QuartzCreateScheduleTranslator"/> from the command it translated —
/// not injected here, because there is no single <see cref="ISchedulerImplementationConfiguration"/>
/// DI can hand a job resolved dynamically per fire; the command that scheduled this job already
/// carried it.
/// </remarks>
public sealed class ScheduledPipelineJob : IJob
{
    /// <summary>The job data key naming the process to execute.</summary>
    public const string ProcessIdKey = "ProcessId";

    /// <summary>The job data key of the Id of the schedule that owns this job, as <see cref="ScheduleKeys"/> writes it (FDW-10876).</summary>
    public const string ScheduleIdKey = "ScheduleId";

    /// <summary>The job data key carrying the time a catch-up run was due (FDW-3788), written round-trip; absent from every other fire.</summary>
    public const string CatchupDueKey = "CatchupDue";

    /// <summary>The trigger type an ordinary fire is recorded with.</summary>
    private const string ScheduledTriggerType = "Scheduled";

    /// <summary>The trigger type a run for the fire times missed while the scheduler was down is recorded with (FDW-3788).</summary>
    private const string CatchupTriggerType = "Catchup";

    /// <summary>The job data key a fire asked for now carries (FDW-8219): POST /schedules/{Name}/fire, or an event; absent from every other fire.</summary>
    public const string ManualFireKey = "ManualFire";

    /// <summary>The trigger type a fire asked for now is recorded with (FDW-8219).</summary>
    private const string ManualTriggerType = "Manual";

    /// <summary>The job data key carrying the number of this attempt on a retry trigger (FDW-4293); absent from a fire that is not a retry, which is attempt 0.</summary>
    public const string RetryAttemptKey = "RetryAttempt";

    /// <summary>The job data key carrying the time the fire being retried was scheduled for (FDW-4293), written round-trip; present exactly when <see cref="RetryAttemptKey"/> is.</summary>
    public const string RetriedFireKey = "RetriedFire";

    /// <summary>The trigger group a retry's one-shot trigger lives in, apart from the schedule's own trigger group so listing and reconciling schedules never see it (FDW-4293).</summary>
    public const string RetryTriggerGroup = "Retries";

    /// <summary>The job data key of the fire's execution item on a retry trigger (FDW-10397); absent when the fire has none.</summary>
    public const string FireItemKey = "FireItem";


    /// <summary>The trigger type a retry of a failed dispatch is recorded with (FDW-4293).</summary>
    private const string RetryTriggerType = "Retry";

    /// <summary>The job data key naming the connection to record execution history in.</summary>
    public const string DataStoreNameKey = "DataStoreName";

    /// <summary>The job data key naming the schema to record execution history in.</summary>
    public const string PathNameKey = "PathName";

    /// <summary>The job data key naming the schedule container, whose history container this appends to.</summary>
    public const string ScheduleContainerNameKey = "ScheduleContainerName";


    private readonly IGenericScheduledExecutionHandler _executionHandler;
    private readonly IScheduleFireRecorder _fireRecorder;
    private readonly IAuthenticationContextAccessor _authenticationContextAccessor;
    private readonly IScheduleConfigurationProvider _schedules;
    private readonly IScheduleRunRecorder _runRecorder;
    private readonly IHostEnvironment _environment;
    private readonly ISlotRole _slot;
    private readonly IPolicies _policies;
    private readonly OwedFires _owedFires;
    private readonly ILogger<ScheduledPipelineJob> _logger;

    /// <summary>Initializes a new instance of the <see cref="ScheduledPipelineJob"/> class.</summary>
    public ScheduledPipelineJob(
        IGenericScheduledExecutionHandler executionHandler,
        IScheduleFireRecorder fireRecorder,
        IAuthenticationContextAccessor authenticationContextAccessor,
        IScheduleConfigurationProvider schedules,
        IScheduleRunRecorder runRecorder,
        IHostEnvironment environment,
        ISlotRole slot,
        IPolicies policies,
        IExecutionTracker tracker,
        ILogger<ScheduledPipelineJob>? logger = null)
    {
        _executionHandler = executionHandler ?? throw new ArgumentNullException(nameof(executionHandler));
        _fireRecorder = fireRecorder ?? throw new ArgumentNullException(nameof(fireRecorder));
        _authenticationContextAccessor = authenticationContextAccessor ?? throw new ArgumentNullException(nameof(authenticationContextAccessor));
        _schedules = schedules ?? throw new ArgumentNullException(nameof(schedules));
        _runRecorder = runRecorder ?? throw new ArgumentNullException(nameof(runRecorder));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _slot = slot ?? throw new ArgumentNullException(nameof(slot));
        _policies = policies ?? throw new ArgumentNullException(nameof(policies));
        _owedFires = new OwedFires(tracker);
        _logger = logger ?? NullLogger<ScheduledPipelineJob>.Instance;
    }

    /// <summary>
    /// Says which kind of fire a trigger's data describes (FDW-4387): an ordinary fire, a catch-up for a time that passed (FDW-3788) or a retry of a failed dispatch (FDW-4293).
    /// </summary>
    /// <remarks>
    /// Why each key is read only where it is present: an ordinary fire carries none of <see cref="CatchupDueKey"/>, <see cref="RetryAttemptKey"/> and <see cref="RetriedFireKey"/>, and
    /// Quartz's <c>GetString</c> throws <see cref="System.Collections.Generic.KeyNotFoundException"/> for an absent key, which failed every ordinary fire before its pipeline started.
    /// A key that is present and empty, not readable as what it holds, or (a retry) without its partner key, is unreadable: the answer names it and the fire records nothing.
    /// There is no default and no fallback.
    /// </remarks>
    /// <param name="data">The merged job data of the fire (the job's data and its trigger's).</param>
    /// <returns>The kind of fire, the time it was scheduled for when that is not the time Quartz says, its retry attempt (0 when it is not a retry), or the key that could not be read.</returns>
    public static ScheduledFireKind ReadFireKind(JobDataMap data)
    {
        ArgumentNullException.ThrowIfNull(data);

        var kind = new ScheduledFireKind(ScheduledTriggerType, null, 0, null);
        if (data.ContainsKey(ManualFireKey))
        {
            // Scheduled for the moment it fired, which the job takes from Quartz's fire time: a fire asked for has no scheduled time of its own.
            kind = kind with { TriggerType = ManualTriggerType };
        }

        if (data.ContainsKey(CatchupDueKey))
        {
            if (!TryReadTime(data.GetString(CatchupDueKey), out var due))
            {
                return kind with { UnreadableKey = CatchupDueKey };
            }

            kind = kind with { TriggerType = CatchupTriggerType, ScheduledFireTime = due };
        }

        if (!data.ContainsKey(RetryAttemptKey))
        {
            return kind;
        }

        Guid? fireItem = null;
        if (data.ContainsKey(FireItemKey))
        {
            if (!Guid.TryParse(data.GetString(FireItemKey), out var item))
            {
                return kind with { UnreadableKey = FireItemKey };
            }

            fireItem = item;
        }

        // The retry replaces a catch-up: a retry of a fire is recorded against the time of that fire. A fire whose first attempt never ended is sent again as attempt 0.
        return int.TryParse(data.GetString(RetryAttemptKey), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var attempt)
            && attempt >= (fireItem is null ? 1 : 0)
            && data.ContainsKey(RetriedFireKey)
            && TryReadTime(data.GetString(RetriedFireKey), out var retriedFire)
                ? kind with { TriggerType = RetryTriggerType, ScheduledFireTime = retriedFire, RetryAttempt = attempt, FireItemId = fireItem }
                : kind with { UnreadableKey = RetryAttemptKey };
    }

    // A round-trip time as the translator writes it; empty or null text is not one.
    private static bool TryReadTime(string? text, out DateTime utc)
    {
        if (DateTimeOffset.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out var time))
        {
            utc = time.UtcDateTime;
            return true;
        }

        utc = default;
        return false;
    }

    /// <inheritdoc />
    public async Task Execute(IJobExecutionContext context)
    {
        // Why no defaults (FDW-902): the create translator writes every one of these keys, so a missing
        // one is a job registered some other way; running it against an empty name would trigger and
        // record nothing identifiable.
        var jobDataMap = context.JobDetail.JobDataMap;
        var jobKey = context.JobDetail.Key.ToString();
        if (jobDataMap.GetString(ProcessIdKey) is not { Length: > 0 } processId)
        {
            QuartzSchedulingLog.JobDataMissing(_logger, jobKey, ProcessIdKey);
            return;
        }

        if (jobDataMap.GetString(ScheduleIdKey) is not { Length: > 0 } scheduleKey)
        {
            QuartzSchedulingLog.JobDataMissing(_logger, jobKey, ScheduleIdKey);
            return;
        }

        if (!ScheduleKeys.TryRead(scheduleKey, out var scheduleId))
        {
            QuartzSchedulingLog.JobHeldByNameNotFired(_logger, jobKey, scheduleKey);
            return;
        }

        if (jobDataMap.GetString(DataStoreNameKey) is not { Length: > 0 } dataStoreName)
        {
            QuartzSchedulingLog.JobDataMissing(_logger, jobKey, DataStoreNameKey);
            return;
        }

        if (jobDataMap.GetString(PathNameKey) is not { Length: > 0 } pathName)
        {
            QuartzSchedulingLog.JobDataMissing(_logger, jobKey, PathNameKey);
            return;
        }

        if (jobDataMap.GetString(ScheduleContainerNameKey) is not { Length: > 0 } scheduleContainerName)
        {
            QuartzSchedulingLog.JobDataMissing(_logger, jobKey, ScheduleContainerNameKey);
            return;
        }

        // Why the fire time when there is no scheduled time: Quartz leaves ScheduledFireTimeUtc null only
        // for a manual fire (TriggerSchedule), which was scheduled for the moment it fired.
        var scheduledFireTime = context.ScheduledFireTimeUtc?.UtcDateTime ?? context.FireTimeUtc.UtcDateTime;
        var actualFireTime = context.FireTimeUtc.UtcDateTime;

        // Why the trigger's data says which kind of fire this is (FDW-3788, FDW-4293, FDW-4387): an ordinary fire carries none of the catch-up and retry keys, so they are read only
        // where they are present. A key that is present and cannot be read fails the fire loudly and records nothing, never a fire due now.
        var fire = ReadFireKind(context.MergedJobDataMap);
        if (fire.UnreadableKey is { } unreadableKey)
        {
            QuartzSchedulingLog.JobDataMissing(_logger, jobKey, unreadableKey);
            return;
        }

        var triggerType = fire.TriggerType;
        var retryAttempt = fire.RetryAttempt;
        if (fire.ScheduledFireTime is { } kindScheduledFireTime)
        {
            scheduledFireTime = kindScheduledFireTime;
        }

        // Why elevated: a background fire has no ClaimsPrincipal, so without this the connection
        // resolves to the deny-everywhere principal and reaches only fn_TenantFilter's shared-row
        // branch — reads come back partial and silent, and an insert whose row is not visible is
        // rejected outright by SchedPolicy's AFTER INSERT block predicate. System elevation is the
        // decision recorded in FDW-767: deliberate, temporary, and it means this run is not
        // tenant-scoped. Revisit by giving the run a real Guid principal.
        using var elevation = new SystemAuthenticationContextScope(_authenticationContextAccessor);

        // Why the fire runs for the schedule's tenant (FDW-9242): the history row of the fire takes its tenant from the session, and a session with no tenant gave every row the
        // default tenant, which every identified caller can read. The schedule row says whose schedule it is, so it is read first, as the retry and the run fields read it, and a schedule
        // that cannot be read stops the fire before anything runs or is recorded.
        var scheduleRow = await ScheduleOf(scheduleId, context.CancellationToken).ConfigureAwait(false);
        if (scheduleRow.IsFailure || scheduleRow.Value is not { } schedule)
        {
            return;
        }

        using var fireScope = schedule.TenantId is { } tenantId
            ? new SystemAuthenticationContextScope(_authenticationContextAccessor, tenantId)
            : new SystemAuthenticationContextScope(_authenticationContextAccessor);

        // The fire as the framework records it (FDW-9505): an execution item until it ends, whose Id the run is started under, and a history row for each attempt.
        // The item is opened before anything can stop the fire, so an open item is a fire still owed (FDW-10397).
        var firing = new ScheduleFire(
            schedule.Id, schedule.Name, schedule.TenantId, processId, triggerType, retryAttempt, scheduledFireTime, actualFireTime,
            dataStoreName, pathName, scheduleContainerName, _environment.ApplicationName, _slot.SlotName);
        if (fire.FireItemId is { } owedItem && !await TakeUp(schedule.Name, owedItem, context.CancellationToken).ConfigureAwait(false))
        {
            return;
        }

        var fireItem = fire.FireItemId is { } sentAgain ? sentAgain : await OpenFire(firing, context.CancellationToken).ConfigureAwait(false);

        // Why a held schedule is skipped and not disabled (FDW-9493): a PauseSchedule policy that pauses for a time keeps an ops.PolicyHold on the schedule, and the schedule
        // stays enabled so it fires again on its own once the hold ends. Each fire in the meantime is recorded as Skipped, so the history says why nothing ran. A schedule that
        // states no tenant belongs to no policy, so it has no hold. A hold that cannot be read stops the attempt, and the fire stays owed: running it could run what a policy paused. The holds are read
        // under the Schedule option of EvaluationSubjectKinds, where the PauseSchedule policy opens them, by the schedule's Id and tenant (FDW-9589: before the fire runs
        // there are no facts of it to send).
        if (schedule.TenantId is { } heldTenant)
        {
            var holds = await _policies.HoldsAt(
                EvaluationSubjectKinds.ByName("Schedule"), schedule.Id, heldTenant, new DateTimeOffset(DateTime.SpecifyKind(actualFireTime, DateTimeKind.Utc)),
                context.CancellationToken).ConfigureAwait(false);
            if (holds.IsFailure || holds.Value is not { } open)
            {
                QuartzSchedulingLog.HoldsNotRead(_logger, schedule.Name, holds.CurrentMessage);
                return;
            }

            if (open.Count > 0)
            {
                // The hold that keeps the schedule paused longest: one with no end, else the one that ends last.
                var hold = open.Any(h => h.HeldUntil is null) ? open.First(h => h.HeldUntil is null) : open.MaxBy(h => h.HeldUntil)!;
                var reason = GenericResult.Failure(QuartzSchedulingLog.FireSkippedByHold(_logger, schedule.Name, hold.EvaluationName, hold.HeldUntil));
                await _fireRecorder.Closed(firing, fireItem, new ProcessStateKinds.Skipped(), reason, context.CancellationToken).ConfigureAwait(false);
                return;
            }
        }

        var result = await _executionHandler.ExecuteScheduledProcess(
            processId,
            scheduleKey,
            scheduledFireTime,
            actualFireTime,
            fireItem,
            metadata: null,
            context.CancellationToken).ConfigureAwait(false);

        // Why the error is set per path (FDW-902): the row's error column holds why a run failed, and
        // nothing on a real success -- a success's CurrentMessage is not an error, and a success with no
        // process result is recorded as Failed, so its row names that reason.
        var failure = FireError(schedule.Name, processId, result);

        var outcome = OutcomeOf(result);
        var status = outcome.Name;

        // The item stays open while an attempt is left; the attempt's history row is written either way.
        var next = NextAttempt(schedule, retryAttempt, result);
        await _fireRecorder.Closed(firing, next is null ? fireItem : null, outcome, failure, context.CancellationToken).ConfigureAwait(false);
        if (next is not null && fireItem is { } openItem)
        {
            await PutOff(openItem, result.CurrentMessage, context.CancellationToken).ConfigureAwait(false);
        }

        // Why a retry asks the schedule's own triggers for the next run (FDW-4293): a retry's trigger fires once and has no next fire time of its own,
        // and writing that over the schedule's NextRunTime would say the schedule never runs again.
        var nextFireTime = string.Equals(triggerType, RetryTriggerType, StringComparison.Ordinal)
            ? await NextScheduledFire(context, scheduleKey).ConfigureAwait(false)
            : context.NextFireTimeUtc;

        await RecordRunFields(schedule, scheduledFireTime, actualFireTime, nextFireTime, status, IsFailure(result), context.CancellationToken).ConfigureAwait(false);

        if (next is { } attempt)
        {
            await ScheduleRetry(context, schedule, attempt, scheduledFireTime, fireItem, context.CancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Builds the one-time trigger of another attempt at a fire (FDW-10397).</summary>
    /// <param name="scheduleKey">The schedule's key (<see cref="ScheduleKeys"/>).</param>
    /// <param name="dueAt">When the fire was due.</param>
    /// <param name="attempt">The number of the attempt.</param>
    /// <param name="fireItem">The fire's execution item, or null.</param>
    /// <param name="sendAt">When to send it.</param>
    /// <returns>The trigger, with no job.</returns>
    internal static TriggerBuilder RetryTrigger(string scheduleKey, DateTimeOffset dueAt, int attempt, Guid? fireItem, DateTimeOffset sendAt)
    {
        var data = new JobDataMap
        {
            [RetryAttemptKey] = attempt.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [RetriedFireKey] = dueAt.ToString("o", System.Globalization.CultureInfo.InvariantCulture),
        };
        if (fireItem is { } item)
        {
            data[FireItemKey] = item.ToString("D", System.Globalization.CultureInfo.InvariantCulture);
        }

        // Why the fire time in the name: one fire has at most one retry per attempt, and a name that repeats means two retries of one fire are being scheduled.
        return TriggerBuilder.Create()
            .WithIdentity(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{scheduleKey}_{dueAt.UtcDateTime:yyyyMMddHHmmss}_{attempt}"), RetryTriggerGroup)
            .StartAt(sendAt)
            .UsingJobData(data);
    }

    // Whether the fire is still owed and its item is Running. A fire that cannot be taken up stays owed: the next reconciliation pass sends it again.
    private async Task<bool> TakeUp(string scheduleName, Guid itemId, System.Threading.CancellationToken cancellationToken)
    {
        var taken = await _owedFires.TakeUp(itemId, _environment.ApplicationName, cancellationToken).ConfigureAwait(false);
        if (taken.IsFailure)
        {
            QuartzSchedulingLog.OwedFireNotChanged(_logger, itemId, taken.CurrentMessage);
            return false;
        }

        if (!taken.Value)
        {
            QuartzSchedulingLog.OwedFireEnded(_logger, scheduleName, itemId);
        }

        return taken.Value;
    }

    private async Task PutOff(Guid itemId, string? reason, System.Threading.CancellationToken cancellationToken)
    {
        var kept = await _owedFires.PutOff(itemId, reason, _environment.ApplicationName, cancellationToken).ConfigureAwait(false);
        if (kept.IsFailure)
        {
            QuartzSchedulingLog.OwedFireNotChanged(_logger, itemId, kept.CurrentMessage);
        }
    }

    // The schedule row of the fire: it states the tenant the fire runs for (none for a schedule that is system-wide by its own definition, IScheduleDefinition.TenantId, which
    // keeps writing shared rows) and the Id its holds are kept under. A schedule that cannot be read has no answer.
    private async Task<IGenericResult<IScheduleImplementationConfiguration>> ScheduleOf(Guid scheduleId, System.Threading.CancellationToken cancellationToken)
    {
        var schedule = await _schedules.Get(scheduleId, ConfigurationLevels.WholeAggregate, ConfigurationReadOptions.WithoutFilledMembers, cancellationToken).ConfigureAwait(false);
        return schedule.IsFailure || schedule.Value is not { } found
            ? GenericResult<IScheduleImplementationConfiguration>.Failure(QuartzSchedulingLog.ScheduleNotReadable(_logger, scheduleId.ToString(), schedule.CurrentMessage))
            : GenericResult<IScheduleImplementationConfiguration>.Success(found);
    }

    // Why a fire failed (FDW-9505): nothing on a real success (a success's CurrentMessage is not an error), the dispatch's own failed result as it came, or the
    // reason of a success with no process result. The result goes whole, not its message: over HTTP the dispatch's failure is the client's (a refused trigger
    // answers UpstreamResourceNotFound or UpstreamRequestInvalid) and carries the ETL host's own code in its details, which the recorder closes the fire with.
    private IGenericResult? FireError(string scheduleName, string processId, IGenericResult<IProcessResult> result)
    {
        if (!result.IsSuccess)
        {
            QuartzSchedulingLog.JobExecutionFailed(_logger, scheduleName, processId, result.CurrentMessage);
            return result;
        }

        return result.Value is null ? GenericResult.Failure(QuartzSchedulingLog.HandlerReturnedNoResult(_logger, scheduleName, processId)) : null;
    }

    // Why only a failure whose code says it can be retried (FDW-4293): the dispatch failed because the ETL did not accept the trigger, and a refusal that
    // would be refused again (a 400, a 403, a schedule that no longer names the pipeline) is not made better by waiting. A run the ETL accepted and
    // later fails is the ETL's to recover (FDW-3783); the scheduler never sees it, because the handler answers Pending the moment the run is queued.
    // Why a one-shot trigger of its own and not a wait here: a wait would hold one of the engine's few threads for the whole delay, and Quartz's
    // own refire has no delay. The retry trigger lives in its own group because it is not the schedule's trigger, and the schedule's own listing and reconciliation look only at that.
    private (int Attempt, DateTimeOffset Due)? NextAttempt(IScheduleImplementationConfiguration schedule, int attempt, IGenericResult<IProcessResult> result)
    {
        if (result.IsSuccess)
        {
            return null;
        }

        if (result.Code is not { IsRetryable: true })
        {
            QuartzSchedulingLog.RetryNotApplicable(_logger, schedule.Name, attempt, result.Code?.Name ?? string.Empty);
            return null;
        }

        if (attempt >= schedule.MaxRetries)
        {
            QuartzSchedulingLog.RetriesExhausted(_logger, schedule.Name, attempt, schedule.MaxRetries);
            return null;
        }

        if (schedule.RetryDelaySeconds < 0)
        {
            QuartzSchedulingLog.RetryNotScheduled(_logger, schedule.Name, attempt + 1, $"its RetryDelaySeconds is {schedule.RetryDelaySeconds}, which is below zero");
            return null;
        }

        return (attempt + 1, DateTimeOffset.UtcNow.AddSeconds(schedule.RetryDelaySeconds));
    }

    private async Task ScheduleRetry(
        IJobExecutionContext context, IScheduleImplementationConfiguration schedule, (int Attempt, DateTimeOffset Due) next, DateTime scheduledFireTime, Guid? fireItem,
        System.Threading.CancellationToken cancellationToken)
    {
        var trigger = RetryTrigger(ScheduleKeys.Of(schedule), new DateTimeOffset(DateTime.SpecifyKind(scheduledFireTime, DateTimeKind.Utc)), next.Attempt, fireItem, next.Due)
            .ForJob(context.JobDetail.Key)
            .Build();

        try
        {
            await context.Scheduler.ScheduleJob(trigger, cancellationToken).ConfigureAwait(false);
        }
        catch (SchedulerException ex)
        {
            QuartzSchedulingLog.RetryNotScheduled(_logger, schedule.Name, next.Attempt, ex.Message);
            return;
        }

        QuartzSchedulingLog.RetryScheduled(_logger, schedule.Name, next.Attempt, schedule.MaxRetries, next.Due);
    }

    // From the schedule's own trigger: a fire sent again can run on a job of its own.
    private static async Task<DateTimeOffset?> NextScheduledFire(IJobExecutionContext context, string scheduleKey)
    {
        var trigger = await context.Scheduler.GetTrigger(new TriggerKey(scheduleKey, "Schedules"), context.CancellationToken).ConfigureAwait(false);
        return trigger?.GetNextFireTimeUtc();
    }

    // Why the handler's own state (FDW-902): a success means the handler did its part, not that the
    // process finished -- EtlDispatch returns Pending once the ETL server has queued the run. Recording
    // "Succeeded" there claimed an outcome nobody had seen, and was not a ProcessStates name, so reading
    // the history back through the collection resolved to nothing.
    // The fire's execution item, or none: a schedule that states no tenant has none, and an item the recorder could not open is logged by it. The fire goes on either way.
    private async Task<Guid?> OpenFire(ScheduleFire firing, System.Threading.CancellationToken cancellationToken)
    {
        var opened = await _fireRecorder.Opened(firing, cancellationToken).ConfigureAwait(false);
        return opened.IsSuccess ? opened.Value : null;
    }

    // How the fire ended: the final state of what it dispatched, or Failed when the dispatch failed or answered no result.
    private static IProcessState OutcomeOf(IGenericResult<IProcessResult> result)
        => result.IsSuccess && result.Value is { } processResult
            ? processResult.FinalState
            : new ProcessStateKinds.Failed();

    // Why the same test as the status (FDW-6144): a fire that is recorded as Failed is a failed fire for the count of failed fires in a row; the caller states it, so no status name is matched downstream.
    private static bool IsFailure(IGenericResult<IProcessResult> result) => !(result.IsSuccess && result.Value is not null);

    // Why (FDW-902): the schedule row's LastRunTime / NextRunTime / LastRunStatus are what a caller
    // reads to see when a schedule last ran and runs next. The host loop that used to write them was
    // deleted when Quartz took over, and nothing else did. NextRunTime is Quartz's own next fire
    // time -- the engine that fires the trigger is the one that knows it. A targeted update, not a
    // versioned save: these are run fields, not a configuration change.
    // Why through the recorder and not an update of the container named in the job data (FDW-4598): the three fields are columns of the schedule's implementation row, which the
    // domain container the job data names does not have, so that update found nothing to set on every fire. The recorder is the provider that owns the columns and takes the
    // schedule's durable Id, which the job carries.
    private async Task RecordRunFields(
        IScheduleImplementationConfiguration fired, DateTime scheduledFireTime, DateTime actualFireTime, DateTimeOffset? nextFireTime, string status, bool fireFailed,
        System.Threading.CancellationToken cancellationToken)
    {
        var schedule = await _schedules.Get(fired.Id, ConfigurationLevels.WholeAggregate, ConfigurationReadOptions.WithoutFilledMembers, cancellationToken).ConfigureAwait(false);
        if (schedule.IsFailure || schedule.Value is not { } found)
        {
            QuartzSchedulingLog.RunFieldsWriteFailed(_logger, fired.Name, schedule.CurrentMessage);
            return;
        }

        var recorded = await _runRecorder.RecordRun(
            found, new DateTimeOffset(DateTime.SpecifyKind(scheduledFireTime, DateTimeKind.Utc)), new DateTimeOffset(DateTime.SpecifyKind(actualFireTime, DateTimeKind.Utc)),
            nextFireTime, status, fireFailed, cancellationToken).ConfigureAwait(false);
        if (recorded.IsFailure)
        {
            QuartzSchedulingLog.RunFieldsWriteFailed(_logger, fired.Name, recorded.CurrentMessage);
            return;
        }

        QuartzSchedulingLog.RunFieldsWritten(_logger, fired.Name, status, nextFireTime);
    }
}
