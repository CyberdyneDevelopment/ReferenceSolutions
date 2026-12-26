using System;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;
using FdwReferenceSchedulers.Quartz.Logging;
using Microsoft.Extensions.Logging;
using Quartz;

namespace FdwReferenceSchedulers.Quartz.ScheduleKinds;

/// <summary>A schedule that fires on a cron expression, in its own time zone.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(QuartzScheduleKinds), "Cron")]
public sealed class CronScheduleKind : QuartzScheduleKindBase
{
    /// <summary>Initializes a new instance of the <see cref="CronScheduleKind"/> class.</summary>
    public CronScheduleKind()
        : base("Cron")
    {
    }

    /// <inheritdoc />
    public override bool FiresOnClock => true;

    /// <inheritdoc />
    public override IGenericResult Build(IGenericSchedule schedule, TriggerKey triggerKey, JobKey? jobKey, Action<ITrigger> take, ILogger logger)
    {
        if (schedule.CronExpression is not { Length: > 0 } cron)
            return GenericResult.Failure(QuartzSchedulingLog.TriggerDataMissing(logger, schedule.ScheduleName, schedule.TriggerType, nameof(schedule.CronExpression)));

        // A cron schedule fires in the zone it states and in no other (FDW-8150): a missing or unknown zone is refused with a code, as a missing
        // expression is, so the translation answers a failure and the reconciliation pass goes on with the other schedules.
        if (schedule.TimeZoneId is not { Length: > 0 } timeZoneId)
            return GenericResult.Failure(QuartzSchedulingLog.TriggerDataMissing(logger, schedule.ScheduleName, schedule.TriggerType, nameof(schedule.TimeZoneId)));
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var zone))
            return GenericResult.Failure(QuartzSchedulingLog.TimeZoneUnknown(logger, schedule.ScheduleName, schedule.TriggerType, timeZoneId));

        QuartzSchedulingLog.TriggerBuilt(logger, schedule.ScheduleName, schedule.TriggerType);
        take(Start(triggerKey, jobKey)
            .WithCronSchedule(cron, x => x.InTimeZone(zone))
            .Build());
        return GenericResult.Success();
    }
}
