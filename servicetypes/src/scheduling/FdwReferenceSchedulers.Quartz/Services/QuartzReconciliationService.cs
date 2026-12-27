using System;
using Fdw.Services.Abstractions;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Services.Scheduling;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using Fdw.Services.Scheduling.Abstractions.OptionTypes;
using Microsoft.Extensions.Logging;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;
using FdwReferenceSchedulers.Quartz.Logging;
using Fdw.Results;

namespace FdwReferenceSchedulers.Quartz.Services;

/// <summary>
/// Reconciles Quartz's live schedule set to <c>sched.Schedule</c>: configuration is the one source
/// of truth. Enabled and missing from the engine → create. Present but changed → update. Disabled
/// but still live → pause (Quartz keeps a paused trigger registered at no cost, so pausing rather
/// than deleting means a later re-enable does not need to rebuild the job).
/// </summary>
/// <remarks>
/// Runs on the inherited poll. The configuration providers raise no change notification, so a
/// config change takes effect on the next evaluation rather than immediately.
/// <see cref="_evaluationLock"/> keeps an overrunning evaluation from overlapping the next one
/// against the same live trigger set.
/// </remarks>
public sealed class QuartzReconciliationService : SchedulerBackgroundServiceBase
{
    private readonly ILogger<QuartzReconciliationService> _logger;
    private readonly IScheduleConfigurationProvider _scheduleProvider;
    private readonly IDomainConfigurationProvider<ISchedulerImplementationConfiguration> _quartzConfigProvider;
    private readonly IQuartzSchedulingFactory _factory;
    private readonly QuartzOwedFires _owedFires;
    private readonly QuartzJobsHeldByName _jobsHeldByName;
    private readonly TimeSpan _interval;
    private readonly SemaphoreSlim _evaluationLock = new(1, 1);

    private int _lastEvaluatedCount;

    /// <summary>Initializes a new instance of the <see cref="QuartzReconciliationService"/> class.</summary>
    public QuartzReconciliationService(
        IScheduleConfigurationProvider scheduleProvider,
        IDomainConfigurationProvider<ISchedulerImplementationConfiguration> quartzConfigProvider,
        IQuartzSchedulingFactory factory,
        QuartzOwedFires owedFires,
        QuartzJobsHeldByName jobsHeldByName,
        IAuthenticationContextAccessor authenticationContextAccessor,
        ISlotRole role,
        TimeSpan interval,
        ILogger<QuartzReconciliationService>? logger = null)
        : base(authenticationContextAccessor, role, logger)
    {
        _scheduleProvider = scheduleProvider ?? throw new ArgumentNullException(nameof(scheduleProvider));
        _quartzConfigProvider = quartzConfigProvider ?? throw new ArgumentNullException(nameof(quartzConfigProvider));
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _owedFires = owedFires ?? throw new ArgumentNullException(nameof(owedFires));
        _jobsHeldByName = jobsHeldByName;
        _interval = interval;
        _logger = logger ?? NullLogger<QuartzReconciliationService>.Instance;

        // Why no change subscription: the configuration providers raise no change notification, so
        // reconciliation is interval-driven. A schedule edit is picked up on the next evaluation
        // rather than immediately.
    }

    /// <inheritdoc />
    protected override TimeSpan EvaluationInterval => _interval;

    /// <inheritdoc />
    protected override int LastEvaluatedCount => _lastEvaluatedCount;

    /// <inheritdoc />
    protected override async Task<IGenericResult> Evaluate(CancellationToken cancellationToken)
    {
        if (!await _evaluationLock.WaitAsync(TimeSpan.Zero, cancellationToken).ConfigureAwait(false))
        {
            // A reconciliation pass is already running (the poll and the Changed event landed at
            // the same time) — that pass will see whatever just changed, so skipping here is
            // correct, not a dropped update.
            return GenericResult.Success();
        }

        try
        {
            return await EvaluateCore(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _evaluationLock.Release();
        }
    }

    // Why a result (FDW-7285): a load that fails is not a pass that finished. Each of the four reads this pass depends on answers the cause's own result when it fails, so the loop logs the
    // cause's code and not a completed pass; nothing here supplies a scheduler row, a language or a schedule list the read did not give.
    private async Task<IGenericResult> EvaluateCore(CancellationToken cancellationToken)
    {
        // Runs in the system context: SchedulerBackgroundServiceBase elevates every pass (FDW-825),
        // so a tenant-scoped schedule is read and registered like any other.

        // Record-only: reconciliation uses the scheduler configuration, not its description; it needs no DescriptionLanguage (FDW-10803). The level and caller are unchanged.
        var configsResult = await _quartzConfigProvider.Get(ConfigurationLevels.WholeAggregate, ConfigurationReadOptions.WithoutFilledMembers, cancellationToken).ConfigureAwait(false);
        if (!configsResult.IsSuccess || configsResult.Value is null)
        {
            return GenericResult.Failure(configsResult.NoValueReason());
        }

        if (configsResult.Value.Count == 0)
        {
            return GenericResult.Failure(QuartzSchedulingLog.NoSchedulerConfiguration(_logger));
        }

        // Why the first row: this reference implementation expects exactly one active Quartz
        // scheduler per host. Reconciling more than one would mean deciding which one owns a given
        // schedule, which sched.Schedule has no column for today.
        var configuration = (ISchedulerImplementationConfiguration)configsResult.Value[0];

        var serviceResult = _factory.Create(configuration);
        if (!serviceResult.IsSuccess || serviceResult.Value is null)
        {
            return GenericResult.Failure(serviceResult.NoValueReason());
        }

        var service = serviceResult.Value;

        // Lean (FDW-7337): the cron, the enabled flag and the pipeline are compared with what Quartz holds; no description is shown and nothing read is saved.
        var schedulesResult = await _scheduleProvider.Get(ConfigurationLevels.WholeAggregate, ConfigurationReadOptions.WithoutFilledMembers, cancellationToken).ConfigureAwait(false);
        if (!schedulesResult.IsSuccess || schedulesResult.Value is null)
        {
            return GenericResult.Failure(schedulesResult.NoValueReason());
        }

        // Before any schedule is stored, so a job under a name and the one under the Id never both fire (FDW-10876).
        var removed = await _jobsHeldByName.Remove(cancellationToken).ConfigureAwait(false);
        if (removed.IsFailure)
        {
            return removed;
        }

        var liveResult = await service.GetSchedules(includeInactive: true, cancellationToken).ConfigureAwait(false);
        if (!liveResult.IsSuccess || liveResult.Value is null)
        {
            return GenericResult.Failure(liveResult.NoValueReason());
        }

        var configured = schedulesResult.Value;
        var live = liveResult.Value.ToDictionary(s => s.ScheduleId, StringComparer.Ordinal);
        var evaluated = 0;

        foreach (var schedule in configured)
        {
            evaluated++;
            var liveSchedule = live.GetValueOrDefault(ScheduleKeys.Of(schedule));

            if (schedule.IsEnabled)
            {
                // Why a job with no trigger (FDW-8219, was skipped since FDW-902): Manual and Event schedules do not fire on a clock, so Quartz holds
                // their job and fires it when asked. A schedule of a kind the scheduler cannot run is refused and its job, if one is left, deleted
                // (FDW-8373); the pass goes on with the others.
                if (await HoldWithoutTrigger(service, schedule, liveSchedule, cancellationToken).ConfigureAwait(false))
                {
                    continue;
                }

                // Why: Quartz drops a Once trigger after it fires, so without this the next pass would
                // re-create it with a start time in the past and it would fire again every minute.
                if (IsSpentOnce(schedule, schedule.LastRunTime))
                    continue;

                var desired = ToGenericSchedule(schedule);
                if (liveSchedule is null)
                {
                    await CreateMissing(service, schedule, desired, cancellationToken).ConfigureAwait(false);
                }
                else if (!string.Equals(liveSchedule.ProcessId, desired.ProcessId, StringComparison.Ordinal))
                {
                    // Why replace, not reschedule (FDW-1088): the pipeline id is the job's data, and rescheduling
                    // changes only its trigger. A job left holding the old id would run the old pipeline.
                    await service.DeleteSchedule(ScheduleKeys.Of(schedule), cancellationToken).ConfigureAwait(false);
                    await service.CreateSchedule(desired, cancellationToken).ConfigureAwait(false);
                }
                else if (!IsSameTrigger(liveSchedule, desired))
                {
                    await service.UpdateSchedule(desired, cancellationToken).ConfigureAwait(false);
                }
                else if (!liveSchedule.IsActive)
                {
                    // Why: disabling pauses the trigger rather than deleting it, so re-enabling finds
                    // the same trigger still registered and paused -- it has to be resumed.
                    await service.ResumeSchedule(ScheduleKeys.Of(schedule), cancellationToken).ConfigureAwait(false);
                }
            }
            else if (liveSchedule is not null)
            {
                await service.PauseSchedule(ScheduleKeys.Of(schedule), cancellationToken).ConfigureAwait(false);
            }
        }

        // Anything live that configuration no longer holds at all (row deleted, not just disabled)
        // gets paused the same way — sched.Schedule, not the engine, decides what should run.
        var configuredKeys = configured.Select(ScheduleKeys.Of).ToHashSet(StringComparer.Ordinal);
        foreach (var liveSchedule in live.Values)
        {
            if (!configuredKeys.Contains(liveSchedule.ScheduleId))
            {
                await service.PauseSchedule(liveSchedule.ScheduleId, cancellationToken).ConfigureAwait(false);
            }
        }

        _lastEvaluatedCount = evaluated;

        // The fires with no accepted run, which Quartz holds in memory only (FDW-10397).
        var sentAgain = await _owedFires.SendAgain(configured, configuration, cancellationToken).ConfigureAwait(false);
        if (sentAgain.IsFailure)
        {
            return sentAgain;
        }

        // Why the list's messages (FDW-8360): a schedule the list left out is stated in them; the loop reads them from the pass's answer and logs each one on every pass.
        return GenericResult.Success(schedulesResult.Messages);
    }

    // The last run time is written when a fire ends, so a fire that was cut off is known only from its execution item (FDW-10397). A Once schedule whose
    // newest fire cannot be read is not created on this pass: it would fire a second time.
    private async Task CreateMissing(
        IFrameworkSchedulingService service, IScheduleImplementationConfiguration schedule, IGenericSchedule desired, CancellationToken cancellationToken)
    {
        var lastFire = schedule.LastRunTime;
        var recorded = await _owedFires.LastDue(schedule.Id, cancellationToken).ConfigureAwait(false);
        if (recorded.IsFailure)
        {
            QuartzSchedulingLog.LastFireNotRead(_logger, schedule.Name, recorded.CurrentMessage);
            if (IsOnce(schedule))
                return;
        }
        else if (recorded.Value is { } due && (lastFire is not { } ran || due > ran))
        {
            lastFire = due;
        }

        if (IsSpentOnce(schedule, lastFire))
            return;

        var created = await service.CreateSchedule(desired, cancellationToken).ConfigureAwait(false);
        if (created.IsSuccess)
        {
            await ApplyMissedFireRule(service, schedule, lastFire, cancellationToken).ConfigureAwait(false);
        }
    }

    // A schedule that has no trigger to keep: a trigger left from when the schedule was clock-driven is deleted with its job, or it would keep firing on the old clock; storing the
    // job each pass keeps its pipeline the row's current one. A schedule of a kind the scheduler cannot run is refused (the kind's failure is logged) and keeps nothing (FDW-8373).
    // Answers whether the schedule was handled here, which is when its kind is refused or fires on no clock.
    private async Task<bool> HoldWithoutTrigger(
        IFrameworkSchedulingService service, IScheduleImplementationConfiguration schedule, IGenericSchedule? liveSchedule, CancellationToken cancellationToken)
    {
        var kind = QuartzTriggers.Kind(schedule.Name, schedule.ScheduleType, _logger);
        if (kind.IsSuccess && kind.Value!.FiresOnClock)
            return false;

        if (kind.IsSuccess)
            QuartzSchedulingLog.ScheduleNotClockDriven(_logger, schedule.Name, schedule.ScheduleType);
        if (liveSchedule is not null)
            await service.DeleteSchedule(ScheduleKeys.Of(schedule), cancellationToken).ConfigureAwait(false);
        if (kind.IsSuccess)
            await service.CreateSchedule(ToGenericSchedule(schedule), cancellationToken).ConfigureAwait(false);

        return true;
    }

    // Why when the trigger is created (FDW-3788): Quartz keeps its triggers in memory, so a trigger is created whenever the scheduler starts, and it computes its next fire from
    // that moment; the fire times that passed while the scheduler was down are gone unless this looks for them. What it does with them is the schedule's own stated rule:
    // Skip drops them and says how many, FireOnce runs the schedule once, due at the latest of them. Only a Cron schedule has fire times to miss. A schedule that never ran has
    // missed nothing, which is logged; a rule that is not one of the collection's is logged and nothing is run, never assumed.
    private async Task ApplyMissedFireRule(
        IFrameworkSchedulingService service, IScheduleImplementationConfiguration schedule, DateTimeOffset? lastFire, CancellationToken cancellationToken)
    {
        if (!string.Equals(schedule.ScheduleType, nameof(Fdw.Services.Scheduling.Abstractions.OptionTypes.TriggerTypeImplementations.Cron), StringComparison.Ordinal))
        {
            return;
        }

        var rule = MissedFireRules.ByName(schedule.MissedFireRule);
        if (ReferenceEquals(rule, MissedFireRules.NotFound))
        {
            QuartzSchedulingLog.MissedFireRuleUnknown(_logger, schedule.Name, schedule.MissedFireRule);
            return;
        }

        if (lastFire is not { } lastRun)
        {
            QuartzSchedulingLog.NeverRan(_logger, schedule.Name);
            return;
        }

        var found = MissedCronFires.Find(
            schedule.Name, schedule.CronExpression ?? string.Empty, schedule.TimeZoneId, lastRun, DateTimeOffset.UtcNow, _logger, cancellationToken);
        if (found.IsFailure || found.Value is not { Count: > 0, First: { } first, Latest: { } latest } missed)
        {
            return;
        }

        if (!rule.FiresOnce)
        {
            QuartzSchedulingLog.MissedFiresSkipped(_logger, schedule.Name, missed.Count, first, latest);
            return;
        }

        QuartzSchedulingLog.MissedFiresCatchingUp(_logger, schedule.Name, missed.Count, first, latest);
        var fired = await service.TriggerCatchup(ScheduleKeys.Of(schedule), latest, cancellationToken).ConfigureAwait(false);
        if (fired.IsFailure)
        {
            QuartzSchedulingLog.CatchupNotStarted(_logger, schedule.Name, fired.CurrentMessage);
        }
    }

    private static bool IsOnce(IScheduleImplementationConfiguration schedule)
        => string.Equals(schedule.ScheduleType, nameof(Fdw.Services.Scheduling.Abstractions.OptionTypes.TriggerTypeImplementations.Once), StringComparison.Ordinal);

    // A Once schedule whose last fire is at or after its execution time has already fired.
    private static bool IsSpentOnce(IScheduleImplementationConfiguration schedule, DateTimeOffset? lastFire)
        => IsOnce(schedule)
           && lastFire is { } lastRun
           && schedule.OneTimeDateTime is { } executeAt
           && lastRun >= executeAt;

    // Why the whole trigger and not the cron string: an Interval or Once schedule carries no cron
    // expression, so comparing cron alone never saw its interval or execution time change. The time
    // zone is compared only for Cron -- Quartz reports a simple trigger in UTC whatever the row says.
    private static bool IsSameTrigger(IGenericSchedule live, IGenericSchedule desired)
        => string.Equals(live.TriggerType, desired.TriggerType, StringComparison.Ordinal)
           && string.Equals(live.CronExpression, desired.CronExpression, StringComparison.Ordinal)
           && live.IntervalSeconds == desired.IntervalSeconds
           && live.ExecuteAtUtc == desired.ExecuteAtUtc
           && (!string.Equals(desired.TriggerType, nameof(Fdw.Services.Scheduling.Abstractions.OptionTypes.TriggerTypeImplementations.Cron), StringComparison.Ordinal)
               || string.Equals(live.TimeZoneId, desired.TimeZoneId, StringComparison.Ordinal));

    private static ReconciledSchedule ToGenericSchedule(IScheduleImplementationConfiguration schedule)
        => new ReconciledSchedule(
            scheduleId: ScheduleKeys.Of(schedule),
            scheduleName: schedule.Name,
            // The pipeline's id, not its name (FDW-1088): the run resolves exactly this pipeline.
            processId: schedule.PipelineId.ToString("D", System.Globalization.CultureInfo.InvariantCulture),
            triggerType: schedule.ScheduleType,
            cronExpression: schedule.CronExpression,
            intervalSeconds: schedule.IntervalSeconds,
            executeAtUtc: schedule.OneTimeDateTime?.UtcDateTime,
            isActive: schedule.IsEnabled,
            timeZoneId: schedule.TimeZoneId,
            nextExecution: schedule.NextRunTime?.UtcDateTime);

    private sealed class ReconciledSchedule : IGenericSchedule
    {
        public ReconciledSchedule(
            string scheduleId, string scheduleName, string processId, string triggerType, string? cronExpression,
            int? intervalSeconds, DateTime? executeAtUtc, bool isActive, string timeZoneId, DateTime? nextExecution)
        {
            ScheduleId = scheduleId;
            ScheduleName = scheduleName;
            ProcessId = processId;
            TriggerType = triggerType;
            CronExpression = cronExpression;
            IntervalSeconds = intervalSeconds;
            ExecuteAtUtc = executeAtUtc;
            IsActive = isActive;
            TimeZoneId = timeZoneId;
            NextExecution = nextExecution;
        }

        public string ScheduleId { get; }
        public string ScheduleName { get; }
        public string ProcessId { get; }
        public string TriggerType { get; }
        public string? CronExpression { get; }
        public int? IntervalSeconds { get; }
        public DateTime? ExecuteAtUtc { get; }
        public DateTime? NextExecution { get; }
        public bool IsActive { get; }
        public string TimeZoneId { get; }
        public IReadOnlyDictionary<string, object>? Metadata => null;
    }
}
