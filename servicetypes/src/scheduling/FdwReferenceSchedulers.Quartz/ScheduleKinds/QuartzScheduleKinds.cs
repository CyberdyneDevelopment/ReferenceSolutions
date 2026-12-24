using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Collections.Attributes;

namespace FdwReferenceSchedulers.Quartz.ScheduleKinds;

/// <summary>
/// The kinds of schedule the Quartz scheduler runs: Cron, Interval and Once fire on a clock; Manual and Event have a job and no trigger.
/// </summary>
/// <remarks>
/// A host can add a TriggerTypes option of its own and its rows read fine; a schedule of a kind that is not here has no way to run and is refused
/// (REFQUARTZ-60007), never stored as if it were Manual.
/// </remarks>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(QuartzScheduleKindBase), typeof(IQuartzScheduleKind), typeof(QuartzScheduleKinds))]
public abstract partial class QuartzScheduleKinds : TypeCollectionBase<QuartzScheduleKindBase, IQuartzScheduleKind>
{
}
