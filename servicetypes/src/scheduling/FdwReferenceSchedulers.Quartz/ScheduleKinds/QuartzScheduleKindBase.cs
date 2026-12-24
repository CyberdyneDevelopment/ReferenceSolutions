using System;
using Fdw.Collections;
using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;
using Microsoft.Extensions.Logging;
using Quartz;

namespace FdwReferenceSchedulers.Quartz.ScheduleKinds;

/// <summary>Base of the kinds of schedule the Quartz scheduler runs.</summary>
public abstract class QuartzScheduleKindBase : TypeOptionBase<QuartzScheduleKindBase>, IQuartzScheduleKind
{
    /// <summary>Initializes a new instance of the <see cref="QuartzScheduleKindBase"/> class.</summary>
    /// <param name="name">The kind's name, the name of its TriggerTypes option.</param>
    protected QuartzScheduleKindBase(string name)
        : base(name)
    {
    }

    /// <inheritdoc />
    public abstract bool FiresOnClock { get; }

    /// <inheritdoc />
    public abstract IGenericResult Build(IGenericSchedule schedule, TriggerKey triggerKey, JobKey? jobKey, Action<ITrigger> take, ILogger logger);

    /// <summary>Starts the trigger of a schedule: its identity, and the job it fires when there is one.</summary>
    /// <param name="triggerKey">The trigger's identity.</param>
    /// <param name="jobKey">The job the trigger fires; null when rescheduling.</param>
    /// <returns>The builder.</returns>
    protected static TriggerBuilder Start(TriggerKey triggerKey, JobKey? jobKey)
        => jobKey is null ? TriggerBuilder.Create().WithIdentity(triggerKey) : TriggerBuilder.Create().WithIdentity(triggerKey).ForJob(jobKey);
}
