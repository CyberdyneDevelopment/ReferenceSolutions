using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Lists the children of a record node, or the top nodes when no parent is named.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListRecordChildren")]
public sealed class ListRecordChildrenHandler : DocumentRecordCommandHandlerBase<ListRecordChildrenCommand, IReadOnlyList<IRecordNode>>
{
    /// <summary>Initializes a new instance of the <see cref="ListRecordChildrenHandler"/> class.</summary>
    public ListRecordChildrenHandler()
        : base("ListRecordChildren")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IRecordNode>>> Handle(ListRecordChildrenCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        command.ParentId is { } parentId
            ? connection.Sql.Rows<IRecordNode>(command.OrganizationId, ReadStatements.Children(command.OrganizationId, parentId), RecordNodeRow.From, cancellationToken)
            : connection.Sql.Rows<IRecordNode>(command.OrganizationId, ReadStatements.TopNodes(command.OrganizationId), RecordNodeRow.From, cancellationToken);
}
