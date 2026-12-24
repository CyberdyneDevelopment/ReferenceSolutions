using System;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Quartz;
using TriggerKinds = Fdw.Services.Scheduling.Abstractions.OptionTypes.TriggerTypeImplementations;

namespace FdwReferenceSchedulers.Quartz.LiveTriggers;

/// <summary>A simple trigger that fires once: the schedule is a once schedule.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(QuartzLiveTriggerKinds), "Once")]
public sealed class OnceLiveTriggerKind : QuartzLiveTriggerKindBase
{
    /// <summary>Initializes a new instance of the <see cref="OnceLiveTriggerKind"/> class.</summary>
    public OnceLiveTriggerKind()
        : base("Once")
    {
    }

    /// <inheritdoc />
    public override bool Matches(ITrigger trigger) => trigger is ISimpleTrigger { RepeatCount: 0 };

    /// <inheritdoc />
    public override LiveTriggerReading Read(ITrigger trigger)
        => new(nameof(TriggerKinds.Once), null, null, ((ISimpleTrigger)trigger).StartTimeUtc.UtcDateTime, TimeZoneInfo.Utc.Id);
}
