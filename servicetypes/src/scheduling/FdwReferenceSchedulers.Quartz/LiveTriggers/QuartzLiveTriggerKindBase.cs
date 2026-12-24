using Fdw.Collections;
using Quartz;

namespace FdwReferenceSchedulers.Quartz.LiveTriggers;

/// <summary>Base class for the shapes of live Quartz trigger a schedule translates to.</summary>
public abstract class QuartzLiveTriggerKindBase : TypeOptionBase<QuartzLiveTriggerKindBase>, IQuartzLiveTriggerKind
{
    /// <summary>Initializes a new instance of the <see cref="QuartzLiveTriggerKindBase"/> class.</summary>
    /// <param name="name">The option name.</param>
    protected QuartzLiveTriggerKindBase(string name)
        : base(name)
    {
    }

    /// <inheritdoc />
    public abstract bool Matches(ITrigger trigger);

    /// <inheritdoc />
    public abstract LiveTriggerReading Read(ITrigger trigger);
}
