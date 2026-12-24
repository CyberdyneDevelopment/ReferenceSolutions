using Fdw.Collections;
using Quartz;

namespace FdwReferenceSchedulers.Quartz.LiveTriggers;

/// <summary>A shape of live Quartz trigger a schedule translates to, and how to read the schedule back from it.</summary>
public interface IQuartzLiveTriggerKind : ITypeOption<int, QuartzLiveTriggerKindBase>
{
    /// <summary>Whether the live trigger is of this shape.</summary>
    /// <param name="trigger">The live trigger.</param>
    /// <returns><c>true</c> when this kind reads it.</returns>
    bool Matches(ITrigger trigger);

    /// <summary>Reads the schedule's trigger data from the live trigger.</summary>
    /// <param name="trigger">A trigger this kind <see cref="Matches"/>.</param>
    /// <returns>The schedule's trigger data.</returns>
    LiveTriggerReading Read(ITrigger trigger);
}
