using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Records that a reminder was sent; the answer says whether it was recorded now.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "RecordReminder")]
public sealed class RecordReminderHandler : DocumentRecordCommandHandlerBase<RecordReminderCommand, bool>
{
    /// <summary>Initializes a new instance of the <see cref="RecordReminderHandler"/> class.</summary>
    public RecordReminderHandler()
        : base("RecordReminder")
    {
    }

    /// <inheritdoc/>
    protected override async Task<IGenericResult<bool>> Handle(RecordReminderCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken)
    {
        if (command.Entry is not { } entry)
            return connection.PartMissing<bool>(command.CommandType, "entry");

        var recorded = await connection.Sql.Unrevised(
            command.CommandType, command.OrganizationId, WriteStatements.RecordReminder(command.OrganizationId, entry), cancellationToken).ConfigureAwait(false);
        return recorded.IsFailure
            ? recorded.ToNewResult<bool>()
            : GenericResult<bool>.Success(recorded.Value > 0);
    }
}
