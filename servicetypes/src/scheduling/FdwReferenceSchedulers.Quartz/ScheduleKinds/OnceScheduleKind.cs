using System;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;
using FdwReferenceSchedulers.Quartz.Logging;
using Microsoft.Extensions.Logging;
using Quartz;

namespace FdwReferenceSchedulers.Quartz.ScheduleKinds;

/// <summary>A schedule that fires once, at a time.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(QuartzScheduleKinds), "Once")]
public sealed class OnceScheduleKind : QuartzScheduleKindBase
{
    /// <summary>Initializes a new instance of the <see cref="OnceScheduleKind"/> class.</summary>
    public OnceScheduleKind()
        : base("Once")
    {
    }

    /// <inheritdoc />
    public override bool FiresOnClock => true;

    /// <inheritdoc />
    public override IGenericResult Build(IGenericSchedule schedule, TriggerKey triggerKey, JobKey? jobKey, Action<ITrigger> take, ILogger logger)
    {
        if (schedule.ExecuteAtUtc is not { } executeAt)
            return GenericResult.Failure(QuartzSchedulingLog.TriggerDataMissing(logger, schedule.ScheduleName, schedule.TriggerType, nameof(schedule.ExecuteAtUtc)));

        QuartzSchedulingLog.TriggerBuilt(logger, schedule.ScheduleName, schedule.TriggerType);
        take(Start(triggerKey, jobKey)
            .StartAt(new DateTimeOffset(DateTime.SpecifyKind(executeAt, DateTimeKind.Utc)))
            .WithSimpleSchedule(x => x.WithRepeatCount(0))
            .Build());
        return GenericResult.Success();
    }
}
