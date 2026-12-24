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

/// <summary>Lists the stored media of a document.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListStoredMedia")]
public sealed class ListStoredMediaHandler : DocumentRecordCommandHandlerBase<ListStoredMediaCommand, IReadOnlyList<IStoredMedia>>
{
    /// <summary>Initializes a new instance of the <see cref="ListStoredMediaHandler"/> class.</summary>
    public ListStoredMediaHandler()
        : base("ListStoredMedia")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IStoredMedia>>> Handle(ListStoredMediaCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IStoredMedia>(
            command.OrganizationId, ReadStatements.Media(command.OrganizationId, command.DocumentId), row => StoredMediaRow.From(row, connection.Logger), cancellationToken);
}
