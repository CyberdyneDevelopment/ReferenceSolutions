using System;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;
using FdwReferenceSchedulers.Quartz.Logging;
using Microsoft.Extensions.Logging;
using Quartz;

namespace FdwReferenceSchedulers.Quartz.ScheduleKinds;

/// <summary>A schedule that fires only when its event is raised: Quartz holds its job and no trigger.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(QuartzScheduleKinds), "Event")]
public sealed class EventScheduleKind : QuartzScheduleKindBase
{
    /// <summary>Initializes a new instance of the <see cref="EventScheduleKind"/> class.</summary>
    public EventScheduleKind()
        : base("Event")
    {
    }

    /// <inheritdoc />
    public override bool FiresOnClock => false;

    /// <inheritdoc />
    public override IGenericResult Build(IGenericSchedule schedule, TriggerKey triggerKey, JobKey? jobKey, Action<ITrigger> take, ILogger logger)
        => GenericResult.Failure(QuartzSchedulingLog.ScheduleNotClockDriven(logger, schedule.ScheduleName, schedule.TriggerType));
}
