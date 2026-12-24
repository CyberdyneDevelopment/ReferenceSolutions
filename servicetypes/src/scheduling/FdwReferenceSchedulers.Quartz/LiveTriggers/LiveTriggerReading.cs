using System;

namespace FdwReferenceSchedulers.Quartz.LiveTriggers;

/// <summary>What a live Quartz trigger says about the schedule it fires, in the schedule's own terms.</summary>
/// <param name="TriggerType">The name of the schedule trigger kind the Quartz trigger came from.</param>
/// <param name="CronExpression">The cron expression, for a cron schedule; otherwise null.</param>
/// <param name="IntervalSeconds">The repeat interval in seconds, for an interval schedule; otherwise null.</param>
/// <param name="ExecuteAtUtc">The one fire time, for a once schedule; otherwise null.</param>
/// <param name="TimeZoneId">The time zone the schedule fires in.</param>
public sealed record LiveTriggerReading(
    string TriggerType,
    string? CronExpression,
    int? IntervalSeconds,
    DateTime? ExecuteAtUtc,
    string TimeZoneId);
