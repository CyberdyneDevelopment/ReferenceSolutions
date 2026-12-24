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

/// <summary>Lists the documents of an organization.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListDocumentRecords")]
public sealed class ListDocumentRecordsHandler : DocumentRecordCommandHandlerBase<ListDocumentRecordsCommand, IReadOnlyList<IDocumentRecord>>
{
    /// <summary>Initializes a new instance of the <see cref="ListDocumentRecordsHandler"/> class.</summary>
    public ListDocumentRecordsHandler()
        : base("ListDocumentRecords")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IDocumentRecord>>> Handle(ListDocumentRecordsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IDocumentRecord>(
            command.OrganizationId, ReadStatements.Documents(command.OrganizationId, command.DocumentType), DocumentRecordRow.From, cancellationToken);
}
