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

/// <summary>Lists the reminder entries of a requirement.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListReminderEntries")]
public sealed class ListReminderEntriesHandler : DocumentRecordCommandHandlerBase<ListReminderEntriesCommand, IReadOnlyList<IReminderEntry>>
{
    /// <summary>Initializes a new instance of the <see cref="ListReminderEntriesHandler"/> class.</summary>
    public ListReminderEntriesHandler()
        : base("ListReminderEntries")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IReminderEntry>>> Handle(ListReminderEntriesCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IReminderEntry>(
            command.OrganizationId, ReadStatements.Reminders(command.OrganizationId, command.RequirementId), reader => ReminderEntryRow.From(reader, connection.Logger), cancellationToken);
}
