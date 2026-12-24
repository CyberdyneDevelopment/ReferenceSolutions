using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Lists the kinds of target a link may reach.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListLinkTargetKinds")]
public sealed class ListLinkTargetKindsHandler : DocumentRecordCommandHandlerBase<ListLinkTargetKindsCommand, IReadOnlyList<string>>
{
    /// <summary>Initializes a new instance of the <see cref="ListLinkTargetKindsHandler"/> class.</summary>
    public ListLinkTargetKindsHandler()
        : base("ListLinkTargetKinds")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<string>>> Handle(ListLinkTargetKindsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        Task.FromResult<IGenericResult<IReadOnlyList<string>>>(GenericResult<IReadOnlyList<string>>.Success(MsSqlDocumentRecordConnection.TargetKinds));
}
