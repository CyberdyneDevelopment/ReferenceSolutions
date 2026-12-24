using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Collections.Attributes;

namespace FdwReferenceSchedulers.Quartz.LiveTriggers;

/// <summary>
/// The shapes of live Quartz trigger a schedule translates to: cron, an indefinitely repeating simple trigger (interval)
/// and a simple trigger that fires once.
/// </summary>
/// <remarks>
/// A live trigger is read by asking each option whether it <c>Matches</c>; the shapes exclude one another. A trigger no
/// option matches is a failure of the read, never read as another kind.
/// </remarks>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(QuartzLiveTriggerKindBase), typeof(IQuartzLiveTriggerKind), typeof(QuartzLiveTriggerKinds))]
public abstract partial class QuartzLiveTriggerKinds : TypeCollectionBase<QuartzLiveTriggerKindBase, IQuartzLiveTriggerKind>
{
}
