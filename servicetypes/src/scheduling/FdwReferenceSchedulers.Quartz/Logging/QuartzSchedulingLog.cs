using System;
using System.Diagnostics.CodeAnalysis;
using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSchedulers.Quartz.Logging;

/// <summary>
/// MessageLogging for Quartz scheduler operations.
/// </summary>
[ExcludeFromCodeCoverage(Justification = "MessageLogging partial class - implementation is source-generated")]
[MessageLoggingTypeCode("REFQUARTZ")]
public static partial class QuartzSchedulingLog
{
    /// <summary>Traces a scheduling command about to be translated and executed against Quartz.</summary>
    [MessageLogging(EventId = 1, Level = LogLevel.Trace, Message = "Translating '{commandType}' command for schedule '{scheduleId}' against Quartz")]
    public static partial IGenericMessage TranslatingCommand(ILogger logger, string commandType, string scheduleId);

    /// <summary>Logs a Quartz job execution failing.</summary>
    [MessageLogging(EventId = 2, Level = LogLevel.Error, Message = "Scheduled job for schedule '{scheduleId}' (process '{processId}') failed: {error}")]
    public static partial IGenericMessage JobExecutionFailed(ILogger logger, string scheduleId, string processId, string? error);

    /// <summary>Logs a Quartz native call throwing.</summary>
    [MessageLogging(EventId = 90001, Level = LogLevel.Error, Message = "Quartz call for schedule '{scheduleId}' failed", ClientMessage = "Quartz call for schedule '{scheduleId}' failed")]
    public static partial IGenericMessage NativeCallFailed(ILogger logger, Exception ex, string scheduleId);

    /// <summary>The scheduler configuration read answered no row, so a reconciliation pass has nothing to reconcile against (FDW-7285).</summary>
    [MessageLogging(EventId = 60005, Level = LogLevel.Error, Message = "No Quartz scheduler configuration row was found, so there is nothing to reconcile the schedules against", ClientMessage = "No Quartz scheduler configuration row was found, so there is nothing to reconcile the schedules against")]
    public static partial IGenericMessage NoSchedulerConfiguration(ILogger logger);

    /// <summary>Traces a Quartz trigger built from a schedule's trigger kind.</summary>
    [MessageLogging(EventId = 4, Level = LogLevel.Trace, Message = "Built a {triggerType} Quartz trigger for schedule '{scheduleId}'")]
    public static partial IGenericMessage TriggerBuilt(ILogger logger, string scheduleId, string triggerType);

    /// <summary>A schedule's trigger kind is missing the value it needs to be scheduled.</summary>
    [MessageLogging(EventId = 60001, Level = LogLevel.Error, Message = "Schedule '{scheduleId}' is a {triggerType} schedule but has no usable {field}, so it cannot be scheduled", ClientMessage = "Schedule '{scheduleId}' is a {triggerType} schedule but has no usable {field}, so it cannot be scheduled")]
    public static partial IGenericMessage TriggerDataMissing(ILogger logger, string scheduleId, string triggerType, string field);

    /// <summary>A schedule does not fire on a clock, so Quartz stores its job with no trigger and fires it only when asked (FDW-8219).</summary>
    // Why Debug: reconciliation meets the same row every pass (once a minute), so a louder level would
    // repeat the same line all day; the row is skipped by design, not by failure.
    [MessageLogging(EventId = 60002, Level = LogLevel.Debug, Message = "Schedule '{scheduleId}' is a {triggerType} schedule, which does not fire on a clock; Quartz stores its job with no trigger and fires it only when asked", ClientMessage = "Schedule '{scheduleId}' is a {triggerType} schedule, which does not fire on a clock; it fires only when asked")]
    public static partial IGenericMessage ScheduleNotClockDriven(ILogger logger, string scheduleId, string triggerType);

    /// <summary>A schedule of a kind the scheduler has no way to run is refused, never stored as if it were Manual (FDW-8373).</summary>
    [MessageLogging(EventId = 60007, Level = LogLevel.Error, Message = "Schedule '{scheduleId}' is a {triggerType} schedule, a kind the Quartz scheduler cannot run; it runs {runnableKinds}", ClientMessage = "Schedule '{scheduleId}' is a {triggerType} schedule, a kind the Quartz scheduler cannot run; it runs {runnableKinds}")]
    public static partial IGenericMessage ScheduleKindNotRunnable(ILogger logger, string scheduleId, string triggerType, string runnableKinds);

    /// <summary>A cron schedule states a time zone the host does not know, so it is refused, never fired in another zone (FDW-8150).</summary>
    [MessageLogging(EventId = 60008, Level = LogLevel.Error, Message = "Schedule '{scheduleId}' is a {triggerType} schedule in the time zone '{timeZoneId}', which this host does not know, so it cannot be scheduled", ClientMessage = "Schedule '{scheduleId}' is a {triggerType} schedule in the time zone '{timeZoneId}', which this host does not know, so it cannot be scheduled")]
    public static partial IGenericMessage TimeZoneUnknown(ILogger logger, string scheduleId, string triggerType, string timeZoneId);

    /// <summary>A fire stopped before it ran because the schedule row it belongs to could not be read, so the tenant it runs for is not known (FDW-9242).</summary>
    [MessageLogging(EventId = 60009, Level = LogLevel.Error, Message = "Schedule '{scheduleId}' did not fire: its row could not be read, so the tenant it runs for is not known ({reason})", ClientMessage = "Schedule '{scheduleId}' did not fire: its row could not be read")]
    public static partial IGenericMessage ScheduleNotReadable(ILogger logger, string scheduleId, string? reason);

    /// <summary>A schedule was asked to fire before the engine stored its job (FDW-8219).</summary>
    // Why not a Quartz failure: a schedule created or enabled less than a reconciliation pass ago has no job yet, and Quartz answers that with an
    // exception that says nothing to the caller. This says what happened and that the next pass, within a minute, stores it.
    [MessageLogging(EventId = 30001, Level = LogLevel.Warning, Message = "Schedule '{scheduleId}' has no job in the engine yet, so it was not fired; the next reconciliation pass stores it", ClientMessage = "Schedule '{scheduleId}' is not ready to fire yet; try again in a minute")]
    public static partial IGenericMessage ScheduleJobNotStored(ILogger logger, string scheduleId);

    /// <summary>Refuses a fire on a copy of an A/B slot app that is standby (FDW-8450): it runs no job, so taking the fire would drop it.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="scheduleId">The schedule asked to fire.</param>
    [MessageLogging(EventId = 40001, Level = LogLevel.Warning, Message = "Schedule '{scheduleId}' was not fired: this copy is standby, and a standby copy runs no job, so nothing was handed to the engine", ClientMessage = "Schedule '{scheduleId}' was not fired because this copy of the scheduler is standby; fire it on the live host")]
    public static partial IGenericMessage FireRefusedStandby(ILogger logger, string scheduleId);

    /// <summary>Refuses a fire on a copy whose slot role cannot be read (FDW-8450); the slot role's own error says why.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="scheduleId">The schedule asked to fire.</param>
    [MessageLogging(EventId = 60006, Level = LogLevel.Error, Message = "Schedule '{scheduleId}' was not fired: the role of this copy could not be read, so it cannot tell whether it may run a job; nothing was handed to the engine", ClientMessage = "Schedule '{scheduleId}' was not fired because this copy of the scheduler cannot tell whether it is live")]
    public static partial IGenericMessage FireRefusedRoleUnknown(ILogger logger, string scheduleId);

    /// <summary>Traces a fire's run fields written back to the schedule row.</summary>
    [MessageLogging(EventId = 7, Level = LogLevel.Trace, Message = "Schedule '{scheduleId}' run recorded: status {status}, next run {nextRunTime}")]
    public static partial IGenericMessage RunFieldsWritten(ILogger logger, string scheduleId, string status, DateTimeOffset? nextRunTime);

    /// <summary>Writing a fire's run fields back to the schedule row failed.</summary>
    [MessageLogging(EventId = 8, Level = LogLevel.Error, Message = "Schedule '{scheduleId}' run fields could not be written back: {reason}")]
    public static partial IGenericMessage RunFieldsWriteFailed(ILogger logger, string scheduleId, string? reason);

    /// <summary>A fired job carries no value for a key its translator always writes.</summary>
    [MessageLogging(EventId = 60003, Level = LogLevel.Error, Message = "Fired Quartz job '{jobKey}' has no '{dataKey}' in its job data", ClientMessage = "Fired Quartz job '{jobKey}' has no '{dataKey}' in its job data")]
    public static partial IGenericMessage JobDataMissing(ILogger logger, string jobKey, string dataKey);

    /// <summary>A live Quartz trigger is of a kind no schedule translates to.</summary>
    [MessageLogging(EventId = 60004, Level = LogLevel.Error, Message = "Live Quartz trigger for schedule '{scheduleId}' is a {triggerClass}, which no schedule kind maps to", ClientMessage = "Live Quartz trigger for schedule '{scheduleId}' is a {triggerClass}, which no schedule kind maps to")]
    public static partial IGenericMessage UnrecognisedTrigger(ILogger logger, string scheduleId, string triggerClass);

    /// <summary>The handler reported success but returned no process result, so the run is recorded as Failed.</summary>
    [MessageLogging(EventId = 12, Level = LogLevel.Error, Message = "Schedule '{scheduleId}' (process '{processId}'): the scheduled execution handler reported success but returned no process result; the run is recorded as Failed")]
    public static partial IGenericMessage HandlerReturnedNoResult(ILogger logger, string scheduleId, string processId);

    /// <summary>A cron schedule's rule is Skip: the fire times it missed while the scheduler was down are dropped (FDW-3788).</summary>
    [MessageLogging(EventId = 13, Level = LogLevel.Information, Message = "Schedule '{scheduleId}' missed {count} cron fire time(s) between {first} and {latest} while the scheduler was down; its rule is Skip, so none is run")]
    public static partial IGenericMessage MissedFiresSkipped(ILogger logger, string scheduleId, int count, DateTimeOffset first, DateTimeOffset latest);

    /// <summary>A cron schedule's rule is FireOnce: it is run once for the fire times it missed (FDW-3788).</summary>
    [MessageLogging(EventId = 14, Level = LogLevel.Information, Message = "Schedule '{scheduleId}' missed {count} cron fire time(s) between {first} and {latest} while the scheduler was down; its rule is FireOnce, so it is run once now, due {latest}")]
    public static partial IGenericMessage MissedFiresCatchingUp(ILogger logger, string scheduleId, int count, DateTimeOffset first, DateTimeOffset latest);

    /// <summary>A schedule that has never run has missed no fire time (FDW-3788).</summary>
    [MessageLogging(EventId = 15, Level = LogLevel.Information, Message = "Schedule '{scheduleId}' has never run, so it has missed no fire time")]
    public static partial IGenericMessage NeverRan(ILogger logger, string scheduleId);

    /// <summary>A schedule states a missed-fire rule that is not one of the collection's, so its missed fire times are not looked for (FDW-3788).</summary>
    [MessageLogging(EventId = 16, Level = LogLevel.Error, Message = "Schedule '{scheduleId}' states the missed-fire rule '{rule}', which is not a rule; its missed fire times are not looked for")]
    public static partial IGenericMessage MissedFireRuleUnknown(ILogger logger, string scheduleId, string rule);

    /// <summary>The fire times a cron schedule missed could not be worked out (FDW-3788).</summary>
    [MessageLogging(EventId = 90002, Level = LogLevel.Error, Message = "The cron fire times that schedule '{scheduleId}' missed could not be worked out: {reason}", ClientMessage = "The cron fire times that schedule '{scheduleId}' missed could not be worked out")]
    public static partial IGenericMessage MissedFiresNotWorkedOut(ILogger logger, string scheduleId, string reason);

    /// <summary>The catch-up run of a schedule could not be started (FDW-3788).</summary>
    [MessageLogging(EventId = 18, Level = LogLevel.Error, Message = "The catch-up run of schedule '{scheduleId}' could not be started: {reason}")]
    public static partial IGenericMessage CatchupNotStarted(ILogger logger, string scheduleId, string? reason);

    /// <summary>The Quartz engine took its instance name and thread count from the scheduler row (FDW-4293).</summary>
    [MessageLogging(EventId = 19, Level = LogLevel.Information, Message = "Quartz engine options read from scheduler '{schedulerName}': instance name '{instanceName}', {threadCount} thread(s)")]
    public static partial IGenericMessage EngineOptionsRead(ILogger logger, string schedulerName, string instanceName, int threadCount);

    /// <summary>The Quartz engine cannot start because the scheduler rows are not exactly one (FDW-4293).</summary>
    [MessageLogging(EventId = 20, Level = LogLevel.Error, Message = "The Quartz engine cannot start: it takes its instance name and thread count from the one Quartz scheduler row, and {rowCount} were found ({reason})")]
    public static partial IGenericMessage EngineSchedulerRowsNotOne(ILogger logger, int rowCount, string? reason);

    /// <summary>The Quartz scheduler row states a value the engine refuses (FDW-4293).</summary>
    [MessageLogging(EventId = 21, Level = LogLevel.Error, Message = "The Quartz engine cannot start: scheduler '{schedulerName}' is refused: {reason}")]
    public static partial IGenericMessage EngineSchedulerRefused(ILogger logger, string schedulerName, string reason);

    /// <summary>A failed dispatch was scheduled to be tried again (FDW-4293).</summary>
    [MessageLogging(EventId = 22, Level = LogLevel.Information, Message = "Schedule '{scheduleId}' failed to dispatch; retry {attempt} of {maxRetries} is due {due}")]
    public static partial IGenericMessage RetryScheduled(ILogger logger, string scheduleId, int attempt, int maxRetries, DateTimeOffset due);

    /// <summary>A failed dispatch is not retried because its failure is not one a retry could mend (FDW-4293).</summary>
    [MessageLogging(EventId = 23, Level = LogLevel.Information, Message = "Schedule '{scheduleId}' failed to dispatch on attempt {attempt}; the failure ({code}) is not one a retry could mend, so it is not retried")]
    public static partial IGenericMessage RetryNotApplicable(ILogger logger, string scheduleId, int attempt, string code);

    /// <summary>A failed dispatch has used all the retries its schedule states (FDW-4293).</summary>
    [MessageLogging(EventId = 24, Level = LogLevel.Warning, Message = "Schedule '{scheduleId}' failed to dispatch on attempt {attempt}; it has used all {maxRetries} retries it states")]
    public static partial IGenericMessage RetriesExhausted(ILogger logger, string scheduleId, int attempt, int maxRetries);

    /// <summary>A retry could not be scheduled (FDW-4293).</summary>
    [MessageLogging(EventId = 25, Level = LogLevel.Error, Message = "Schedule '{scheduleId}' failed to dispatch and retry {attempt} could not be scheduled: {reason}")]
    public static partial IGenericMessage RetryNotScheduled(ILogger logger, string scheduleId, int attempt, string? reason);

    /// <summary>A trigger fired on a copy that is standby, and the fire was vetoed (FDW-6055).</summary>
    [MessageLogging(EventId = 26, Level = LogLevel.Trace, Message = "Trigger '{triggerKey}' of job '{jobKey}' fired on a standby copy; the fire is vetoed and the job does not run")]
    public static partial IGenericMessage FireVetoedStandby(ILogger logger, string triggerKey, string jobKey);

    /// <summary>A trigger fired on a copy that cannot learn its role, and the fire was skipped (FDW-6055).</summary>
    [MessageLogging(EventId = 27, Level = LogLevel.Warning, Message = "Trigger '{triggerKey}' of job '{jobKey}' fired on a copy that cannot read its role ({reason}); the fire is skipped and the job does not run, and the role is read again at the next fire")]
    public static partial IGenericMessage FireSkippedRoleUnreadable(ILogger logger, string triggerKey, string jobKey, string? reason);

    /// <summary>A fire was skipped because a policy keeps its schedule paused (FDW-9493); the fire is recorded as Skipped.</summary>
    [MessageLogging(EventId = 28, Level = LogLevel.Information, Message = "Schedule '{scheduleId}' did not fire: the evaluation '{evaluationName}' paused it until {heldUntil}; the fire is recorded as skipped")]
    public static partial IGenericMessage FireSkippedByHold(ILogger logger, string scheduleId, string evaluationName, DateTimeOffset? heldUntil);

    /// <summary>A fire stopped before it ran because the policy holds on its schedule could not be read (FDW-9493).</summary>
    [MessageLogging(EventId = 60010, Level = LogLevel.Error, Message = "Schedule '{scheduleId}' did not fire: the policy holds on it could not be read ({reason})", ClientMessage = "Schedule '{scheduleId}' did not fire: its holds could not be read")]
    public static partial IGenericMessage HoldsNotRead(ILogger logger, string scheduleId, string? reason);

    /// <summary>An open fire was given to Quartz again (FDW-10397).</summary>
    [MessageLogging(EventId = 29, Level = LogLevel.Information, Message = "The fire of schedule '{scheduleId}' due at {dueAt} has no accepted run after {failedAttempts} failed attempts; it is sent again at {sendAt}")]
    public static partial IGenericMessage OwedFireSentAgain(ILogger logger, string scheduleId, DateTimeOffset dueAt, int failedAttempts, DateTimeOffset sendAt);

    /// <summary>A fire to send again had ended (FDW-10397).</summary>
    [MessageLogging(EventId = 30, Level = LogLevel.Information, Message = "Execution item {itemId} of a fire of schedule '{scheduleId}' has ended; the fire is not sent again")]
    public static partial IGenericMessage OwedFireEnded(ILogger logger, string scheduleId, Guid itemId);

    /// <summary>The item of an open fire could not be changed (FDW-10397).</summary>
    [MessageLogging(EventId = 31, Level = LogLevel.Error, Message = "Execution item {itemId} of an open fire was not changed: {reason}")]
    public static partial IGenericMessage OwedFireNotChanged(ILogger logger, Guid itemId, string? reason);

    /// <summary>An open fire was cancelled because its schedule is disabled or deleted (FDW-10397).</summary>
    [MessageLogging(EventId = 32, Level = LogLevel.Information, Message = "The fire of schedule {scheduleId} due at {dueAt} is not sent again: the schedule is disabled or deleted")]
    public static partial IGenericMessage OwedFireCancelled(ILogger logger, Guid scheduleId, DateTimeOffset dueAt);

    /// <summary>The schedule of an open fire could not be read (FDW-10397).</summary>
    [MessageLogging(EventId = 33, Level = LogLevel.Warning, Message = "The fire of schedule {scheduleId} due at {dueAt} waits: the schedule could not be read ({reason})")]
    public static partial IGenericMessage OwedFireScheduleNotRead(ILogger logger, Guid scheduleId, DateTimeOffset dueAt, string? reason);

    /// <summary>The newest recorded fire of a schedule could not be read (FDW-10397).</summary>
    [MessageLogging(EventId = 34, Level = LogLevel.Error, Message = "The newest fire of schedule '{scheduleId}' could not be read: {reason}")]
    public static partial IGenericMessage LastFireNotRead(ILogger logger, string scheduleId, string? reason);

    /// <summary>Logs that a job held under a schedule's name was removed (FDW-10876).</summary>
    [MessageLogging(EventId = 35, Level = LogLevel.Information, Message = "Quartz job '{jobKey}' was held under a schedule's name, as an earlier version stored it; it is removed, and an enabled schedule is stored under its Id")]
    public static partial IGenericMessage JobHeldByNameRemoved(ILogger logger, string jobKey);

    /// <summary>The jobs held under schedule names could not be removed, so no schedule is stored on this pass (FDW-10876).</summary>
    [MessageLogging(EventId = 90003, Level = LogLevel.Error, Message = "The Quartz jobs held under schedule names could not be removed, so no schedule is stored on this pass", ClientMessage = "The Quartz jobs held under schedule names could not be removed")]
    public static partial IGenericMessage JobsHeldByNameNotRemoved(ILogger logger, Exception ex);

    /// <summary>A job held under a schedule's name came due before it was removed; nothing runs (FDW-10876).</summary>
    [MessageLogging(EventId = 60011, Level = LogLevel.Warning, Message = "Quartz job '{jobKey}' did not fire: it holds '{scheduleName}', a schedule's name and not its Id; the next reconciliation pass removes it", ClientMessage = "Quartz job '{jobKey}' did not fire: it holds a schedule's name and not its Id")]
    public static partial IGenericMessage JobHeldByNameNotFired(ILogger logger, string jobKey, string scheduleName);
}
