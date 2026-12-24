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

/// <summary>Lists the links that leave a document.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListLinksFrom")]
public sealed class ListLinksFromHandler : DocumentRecordCommandHandlerBase<ListLinksFromCommand, IReadOnlyList<IDocumentLink>>
{
    /// <summary>Initializes a new instance of the <see cref="ListLinksFromHandler"/> class.</summary>
    public ListLinksFromHandler()
        : base("ListLinksFrom")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IDocumentLink>>> Handle(ListLinksFromCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IDocumentLink>(
            command.OrganizationId, ReadStatements.LinksFrom(command.OrganizationId, command.DocumentId), DocumentLinkRow.From, cancellationToken);
}
