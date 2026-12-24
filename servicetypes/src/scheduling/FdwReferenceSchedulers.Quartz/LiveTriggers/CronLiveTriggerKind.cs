using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Quartz;
using TriggerKinds = Fdw.Services.Scheduling.Abstractions.OptionTypes.TriggerTypeImplementations;

namespace FdwReferenceSchedulers.Quartz.LiveTriggers;

/// <summary>A cron trigger: the schedule is a cron schedule.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(QuartzLiveTriggerKinds), "Cron")]
public sealed class CronLiveTriggerKind : QuartzLiveTriggerKindBase
{
    /// <summary>Initializes a new instance of the <see cref="CronLiveTriggerKind"/> class.</summary>
    public CronLiveTriggerKind()
        : base("Cron")
    {
    }

    /// <inheritdoc />
    public override bool Matches(ITrigger trigger) => trigger is ICronTrigger;

    /// <inheritdoc />
    public override LiveTriggerReading Read(ITrigger trigger)
    {
        var cron = (ICronTrigger)trigger;
        return new LiveTriggerReading(nameof(TriggerKinds.Cron), cron.CronExpressionString, null, null, cron.TimeZone.Id);
    }
}
