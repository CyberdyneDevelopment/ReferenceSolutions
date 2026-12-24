using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Results;

namespace FdwReferenceEtlJobs.Endpoints.Triggers;

/// <summary>How a run of one execution item type is started from the trigger route (FDW-9533).</summary>
public interface IItemTrigger : ITypeOption<int, ItemTriggerBase>
{
    /// <summary>Gets the name of the execution item type this trigger starts, as its <c>ExecutionItemTypes</c> option states it.</summary>
    string ItemTypeName { get; }

    /// <summary>Gets the name of the execution item type a run this trigger starts is recorded as, as its <c>ExecutionItemTypes</c> option states it.</summary>
    string RecordedItemTypeName { get; }

    /// <summary>Starts a run of the item the request states.</summary>
    /// <param name="request">What to start and why.</param>
    /// <param name="context">The caller, the request's services and the logger.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The run and its status, or the refusal.</returns>
    Task<IGenericResult<UnifiedTriggerResponse>> Trigger(UnifiedTriggerRequest request, ItemTriggerContext context, CancellationToken cancellationToken = default);

    /// <summary>Starts a run this trigger recorded and held for approval, once it is approved (FDW-1740).</summary>
    /// <param name="execution">The run that was held.</param>
    /// <param name="context">The caller, the request's services and the logger.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Success when the run was handed on, or why it was not.</returns>
    Task<IGenericResult> Release(IExecutionItem execution, ItemTriggerContext context, CancellationToken cancellationToken = default);
}
