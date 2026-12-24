using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Writers;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Removes a definition and its child lists at the level the ids say, in one transaction (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "RemoveDocumentDefinition")]
public sealed class RemoveDocumentDefinitionHandler : DocumentRecordCommandHandlerBase<RemoveDocumentDefinitionCommand, bool>
{
    /// <summary>Initializes a new instance of the <see cref="RemoveDocumentDefinitionHandler"/> class.</summary>
    public RemoveDocumentDefinitionHandler()
        : base("RemoveDocumentDefinition")
    {
    }

    /// <inheritdoc/>
    protected override async Task<IGenericResult<bool>> Handle(RemoveDocumentDefinitionCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken)
    {
        var writer = DocumentDefinitionWriters.ByName(command.Kind);
        if (ReferenceEquals(writer, DocumentDefinitionWriters.NotFound))
            return connection.DefinitionKindUnknown<bool>(command.Kind, string.Join(", ", DocumentDefinitionWriters.All().Select(known => known.Name)));

        var removed = await connection.Sql.Unrevised(
            command.CommandType, command.TenantId, writer.Remove(command.TenantId, command.OrganizationId, command.DefinitionId), cancellationToken).ConfigureAwait(false);
        if (removed.IsFailure)
            return removed.ToNewResult<bool>();

        return removed.Value == 0
            ? connection.DefinitionNotFound<bool>(command.Kind, command.TenantId, command.OrganizationId, command.DefinitionId)
            : GenericResult<bool>.Success(true);
    }
}
