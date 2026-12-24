using System;
using Fdw.Collections;
using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;
using Microsoft.Extensions.Logging;
using Quartz;

namespace FdwReferenceSchedulers.Quartz.ScheduleKinds;

/// <summary>
/// A kind of schedule the Quartz scheduler runs (FDW-8373).
/// </summary>
/// <remarks>
/// The scheduler resolves a schedule's kind by name from <see cref="QuartzScheduleKinds"/>. A kind that is not in the collection is refused, never
/// read as another kind. Kinds are named as the TriggerTypes options are.
/// </remarks>
public interface IQuartzScheduleKind : ITypeOption<int, QuartzScheduleKindBase>
{
    /// <summary>Gets a value indicating whether the kind fires on a clock. A kind that does not has its job stored with no trigger and fires only when asked.</summary>
    bool FiresOnClock { get; }

    /// <summary>Builds the Quartz trigger of a schedule of this kind.</summary>
    /// <remarks>
    /// Why the trigger is handed to <paramref name="take"/> and not returned: the Collections generator writes a method's return type without
    /// <c>global::</c> (a parameter's it does qualify), and <c>Quartz.ITrigger</c> inside this project's own <c>Quartz</c> namespace resolves to that
    /// namespace and fails (CS0234). <c>IDescriptionQueries.Take</c> hands its text over the same way.
    /// </remarks>
    /// <param name="schedule">The schedule.</param>
    /// <param name="triggerKey">The trigger's identity.</param>
    /// <param name="jobKey">The job the trigger fires; null when rescheduling, where Quartz keeps the existing job.</param>
    /// <param name="take">Takes the trigger when it is built.</param>
    /// <param name="logger">The logger.</param>
    /// <returns>Success once <paramref name="take"/> has the trigger, or a failure naming what the schedule lacks, or that the kind has no trigger.</returns>
    IGenericResult Build(IGenericSchedule schedule, TriggerKey triggerKey, JobKey? jobKey, Action<ITrigger> take, ILogger logger);
}
