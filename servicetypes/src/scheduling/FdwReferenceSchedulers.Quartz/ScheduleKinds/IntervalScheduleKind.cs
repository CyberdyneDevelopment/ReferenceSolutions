using System;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;
using FdwReferenceSchedulers.Quartz.Logging;
using Microsoft.Extensions.Logging;
using Quartz;

namespace FdwReferenceSchedulers.Quartz.ScheduleKinds;

/// <summary>A schedule that fires again and again after a number of seconds.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(QuartzScheduleKinds), "Interval")]
public sealed class IntervalScheduleKind : QuartzScheduleKindBase
{
    /// <summary>Initializes a new instance of the <see cref="IntervalScheduleKind"/> class.</summary>
    public IntervalScheduleKind()
        : base("Interval")
    {
    }

    /// <inheritdoc />
    public override bool FiresOnClock => true;

    /// <inheritdoc />
    public override IGenericResult Build(IGenericSchedule schedule, TriggerKey triggerKey, JobKey? jobKey, Action<ITrigger> take, ILogger logger)
    {
        if (schedule.IntervalSeconds is not { } seconds || seconds <= 0)
            return GenericResult.Failure(QuartzSchedulingLog.TriggerDataMissing(logger, schedule.ScheduleName, schedule.TriggerType, nameof(schedule.IntervalSeconds)));

        // Why StartNow: an interval schedule that has never run is due immediately, as the deleted host loop treated it (IsDue with no last run).
        QuartzSchedulingLog.TriggerBuilt(logger, schedule.ScheduleName, schedule.TriggerType);
        take(Start(triggerKey, jobKey)
            .StartNow()
            .WithSimpleSchedule(x => x.WithIntervalInSeconds(seconds).RepeatForever())
            .Build());
        return GenericResult.Success();
    }
}
