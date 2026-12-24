using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections;
using Fdw.Collections.Attributes;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Results;

namespace FdwReferenceEtlJobs.Endpoints.Triggers;

/// <summary>The base of a trigger option: the execution item type it starts, and how (FDW-9533).</summary>
public abstract class ItemTriggerBase : TypeOptionBase<ItemTriggerBase>, IItemTrigger
{
    /// <summary>Initializes a new instance of the <see cref="ItemTriggerBase"/> class.</summary>
    /// <param name="name">The trigger's name.</param>
    /// <param name="itemTypeName">The name of the execution item type it starts, taken from that type's <c>ExecutionItemTypes</c> option.</param>
    /// <param name="recordedItemTypeName">The name of the execution item type a run it starts is recorded as, taken from that type's <c>ExecutionItemTypes</c> option.</param>
    protected ItemTriggerBase(string name, string itemTypeName, string recordedItemTypeName)
        : base(name)
    {
        ItemTypeName = itemTypeName;
        RecordedItemTypeName = recordedItemTypeName;
    }

    /// <inheritdoc />
    [TypeLookup("ByItemTypeName")]
    public string ItemTypeName { get; }

    /// <inheritdoc />
    [TypeLookup("ByRecordedItemTypeName")]
    public string RecordedItemTypeName { get; }

    /// <inheritdoc />
    public abstract Task<IGenericResult<UnifiedTriggerResponse>> Trigger(UnifiedTriggerRequest request, ItemTriggerContext context, CancellationToken cancellationToken = default);

    /// <inheritdoc />
    public abstract Task<IGenericResult> Release(IExecutionItem execution, ItemTriggerContext context, CancellationToken cancellationToken = default);
}
