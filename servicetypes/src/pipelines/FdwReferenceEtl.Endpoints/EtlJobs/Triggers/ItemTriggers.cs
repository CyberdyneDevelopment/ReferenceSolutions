using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections;
using Fdw.Collections.Attributes;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Results;
using FdwReferenceEtl.Endpoints.Execution.Logging;

namespace FdwReferenceEtlJobs.Endpoints.Triggers;

/// <summary>
/// The execution item types the trigger route can start, each with how it is started and how a run of it held for approval is released (FDW-9533).
/// The trigger route looks a type's trigger up with <c>ByItemTypeName</c>; a type with no trigger is <c>NotFound</c>, and the route answers 501. The
/// approve route looks up the trigger of a held run with <c>ByRecordedItemTypeName</c>. A new type is started by adding its option here.
/// </summary>
[TypeCollection(typeof(ItemTriggerBase), typeof(IItemTrigger), typeof(ItemTriggers))]
[ExcludeFromCodeCoverage]
public abstract partial class ItemTriggers : TypeCollectionBase<ItemTriggerBase, IItemTrigger>
{
    /// <summary>Releases a held run through the trigger that records a run as the run's execution item type (FDW-9533).</summary>
    /// <param name="execution">The run that was held.</param>
    /// <param name="context">The caller, the request's services and the logger.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Success when the run was handed on; the trigger's refusal; or, for a type no trigger records a run as, <c>ExecutionTypeHasNoTrigger</c> with the type.</returns>
    public static Task<IGenericResult> Release(IExecutionItem execution, ItemTriggerContext context, CancellationToken cancellationToken = default)
    {
        var trigger = ByRecordedItemTypeName(execution.ItemType.Name);
        return ReferenceEquals(trigger, NotFound)
            ? Task.FromResult<IGenericResult>(GenericResult.Failure(ExecutionLog.ExecutionTypeHasNoTrigger(context.Logger, execution.Id, execution.ItemType.Name)))
            : trigger.Release(execution, context, cancellationToken);
    }
}
