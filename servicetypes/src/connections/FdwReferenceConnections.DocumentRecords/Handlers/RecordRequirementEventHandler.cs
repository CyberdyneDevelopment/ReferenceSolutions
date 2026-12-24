using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Records an event taken on a requirement; recording the same event again writes nothing (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "RecordRequirementEvent")]
public sealed class RecordRequirementEventHandler : DocumentRecordCommandHandlerBase<RecordRequirementEventCommand, bool>
{
    /// <summary>Initializes a new instance of the <see cref="RecordRequirementEventHandler"/> class.</summary>
    public RecordRequirementEventHandler()
        : base("RecordRequirementEvent")
    {
    }

    /// <inheritdoc/>
    protected override async Task<IGenericResult<bool>> Handle(RecordRequirementEventCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken)
    {
        if (command.Step is not { } step)
            return connection.PartMissing<bool>(command.CommandType, "event");

        var recorded = await connection.Sql.Unrevised(
            command.CommandType, command.OrganizationId, WriteStatements.RecordRequirementEvent(command.OrganizationId, step), cancellationToken).ConfigureAwait(false);
        return recorded.IsFailure
            ? recorded.ToNewResult<bool>()
            : GenericResult<bool>.Success(recorded.Value > 0);
    }
}
