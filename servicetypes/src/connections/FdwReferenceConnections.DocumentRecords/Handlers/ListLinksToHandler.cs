using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Documents.Records.Abstractions.Links;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Lists the links that reach a target.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListLinksTo")]
public sealed class ListLinksToHandler : DocumentRecordCommandHandlerBase<ListLinksToCommand, IReadOnlyList<IDocumentLink>>
{
    /// <summary>Initializes a new instance of the <see cref="ListLinksToHandler"/> class.</summary>
    public ListLinksToHandler()
        : base("ListLinksTo")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IDocumentLink>>> Handle(ListLinksToCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IDocumentLink>(
            command.OrganizationId, ReadStatements.LinksTo(command.OrganizationId, command.TargetKind, command.TargetId), DocumentLinkRow.From, cancellationToken);
}
