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

/// <summary>Lists the reminders sent about a document, oldest first (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListDocumentReminders")]
public sealed class ListDocumentRemindersHandler : DocumentRecordCommandHandlerBase<ListDocumentRemindersCommand, IReadOnlyList<IReminderEntry>>
{
    /// <summary>Initializes a new instance of the <see cref="ListDocumentRemindersHandler"/> class.</summary>
    public ListDocumentRemindersHandler()
        : base("ListDocumentReminders")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IReminderEntry>>> Handle(ListDocumentRemindersCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IReminderEntry>(
            command.OrganizationId, ReadStatements.DocumentReminders(command.OrganizationId, command.DocumentId), reader => ReminderEntryRow.From(reader, connection.Logger), cancellationToken);
}
