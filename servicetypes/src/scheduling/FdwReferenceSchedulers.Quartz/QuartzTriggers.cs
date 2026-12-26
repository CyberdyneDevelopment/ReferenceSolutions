using System;
using System.Linq;
using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;
using FdwReferenceSchedulers.Quartz.Logging;
using FdwReferenceSchedulers.Quartz.ScheduleKinds;
using Microsoft.Extensions.Logging;
using Quartz;

namespace FdwReferenceSchedulers.Quartz;

/// <summary>
/// Resolves a schedule's kind and builds its Quartz trigger (FDW-902, FDW-8373).
/// </summary>
/// <remarks>
/// Why one place: the create and update translators and the reconciliation pass all need the same kind and trigger. The kind is resolved by name from
/// <see cref="QuartzScheduleKinds"/>, not a registry lookup: the TriggerTypes options are restricted to their own compilation, so ByName on them
/// would not find them. A kind that is not in the collection is a failure, never another kind.
/// </remarks>
public static class QuartzTriggers
{
    /// <summary>Resolves the kind of a schedule.</summary>
    /// <param name="scheduleName">The schedule's name, for the refusal.</param>
    /// <param name="triggerType">The schedule's kind, the name of its TriggerTypes option.</param>
    /// <param name="logger">The logger.</param>
    /// <returns>The kind, or a failure (REFQUARTZ-60007) stating the kinds the scheduler runs.</returns>
    public static IGenericResult<IQuartzScheduleKind> Kind(string scheduleName, string triggerType, ILogger logger)
    {
        var kind = QuartzScheduleKinds.ByName(triggerType);
        return ReferenceEquals(kind, QuartzScheduleKinds.NotFound)
            ? GenericResult<IQuartzScheduleKind>.Failure(QuartzSchedulingLog.ScheduleKindNotRunnable(
                logger, scheduleName, triggerType, string.Join(", ", QuartzScheduleKinds.All().Select(runnable => runnable.Name))))
            : GenericResult<IQuartzScheduleKind>.Success(kind);
    }

    /// <summary>Builds the trigger for <paramref name="schedule"/>.</summary>
    /// <param name="schedule">The schedule.</param>
    /// <param name="triggerKey">The trigger's identity.</param>
    /// <param name="jobKey">The job the trigger fires; null when rescheduling, where Quartz keeps the existing job.</param>
    /// <param name="logger">The logger.</param>
    /// <returns>The trigger, or a failure naming what the schedule lacks or that its kind cannot run or has no trigger.</returns>
    public static IGenericResult<ITrigger> Build(IGenericSchedule schedule, TriggerKey triggerKey, JobKey? jobKey, ILogger logger)
    {
        if (schedule is null) throw new ArgumentNullException(nameof(schedule));

        var kind = Kind(schedule.ScheduleName, schedule.TriggerType, logger);
        if (kind.IsFailure)
            return kind.ToNewResult<ITrigger>();

        ITrigger? built = null;
        return kind.Value!.Build(schedule, triggerKey, jobKey, trigger => built = trigger, logger).ToNewResult<ITrigger>(built!);
    }
}
