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

/// <summary>Lists the state changes of a document.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListStateChanges")]
public sealed class ListStateChangesHandler : DocumentRecordCommandHandlerBase<ListStateChangesCommand, IReadOnlyList<IStateChange>>
{
    /// <summary>Initializes a new instance of the <see cref="ListStateChangesHandler"/> class.</summary>
    public ListStateChangesHandler()
        : base("ListStateChanges")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IStateChange>>> Handle(ListStateChangesCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IStateChange>(
            command.OrganizationId, ReadStatements.StateChanges(command.OrganizationId, command.DocumentId), StateChangeRow.From, cancellationToken);
}
