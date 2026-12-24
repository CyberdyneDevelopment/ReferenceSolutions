using System;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Quartz;
using Quartz.Impl.Triggers;
using TriggerKinds = Fdw.Services.Scheduling.Abstractions.OptionTypes.TriggerTypeImplementations;

namespace FdwReferenceSchedulers.Quartz.LiveTriggers;

/// <summary>A simple trigger that repeats indefinitely: the schedule is an interval schedule.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(QuartzLiveTriggerKinds), "Interval")]
public sealed class IntervalLiveTriggerKind : QuartzLiveTriggerKindBase
{
    /// <summary>Initializes a new instance of the <see cref="IntervalLiveTriggerKind"/> class.</summary>
    public IntervalLiveTriggerKind()
        : base("Interval")
    {
    }

    /// <inheritdoc />
    public override bool Matches(ITrigger trigger) => trigger is ISimpleTrigger { RepeatCount: SimpleTriggerImpl.RepeatIndefinitely };

    /// <inheritdoc />
    /// <remarks>Why UTC: a simple trigger has no time zone; it fires on an interval from its start.</remarks>
    public override LiveTriggerReading Read(ITrigger trigger)
        => new(nameof(TriggerKinds.Interval), null, (int)((ISimpleTrigger)trigger).RepeatInterval.TotalSeconds, null, TimeZoneInfo.Utc.Id);
}
