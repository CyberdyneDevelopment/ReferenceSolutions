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

/// <summary>Lists a page of an organization's reminders, newest first (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListLatestReminders")]
public sealed class ListLatestRemindersHandler : DocumentRecordCommandHandlerBase<ListLatestRemindersCommand, IReadOnlyList<IReminderEntry>>
{
    /// <summary>Initializes a new instance of the <see cref="ListLatestRemindersHandler"/> class.</summary>
    public ListLatestRemindersHandler()
        : base("ListLatestReminders")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IReminderEntry>>> Handle(ListLatestRemindersCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IReminderEntry>(
            command.OrganizationId, ReadStatements.LatestReminders(command.OrganizationId, command.Skip, command.Take), reader => ReminderEntryRow.From(reader, connection.Logger), cancellationToken);
}
