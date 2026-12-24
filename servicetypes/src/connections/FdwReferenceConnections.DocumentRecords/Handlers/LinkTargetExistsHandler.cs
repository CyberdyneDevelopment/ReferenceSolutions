using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Documents.Records.Abstractions.Results;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Logging;
using FdwReferenceConnections.DocumentRecords.Sql;
using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Says whether the target a link reaches exists.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "LinkTargetExists")]
public sealed class LinkTargetExistsHandler : DocumentRecordCommandHandlerBase<LinkTargetExistsCommand, bool>
{
    /// <summary>Initializes a new instance of the <see cref="LinkTargetExistsHandler"/> class.</summary>
    public LinkTargetExistsHandler()
        : base("LinkTargetExists")
    {
    }

    /// <inheritdoc/>
    protected override async Task<IGenericResult<bool>> Handle(LinkTargetExistsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken)
    {
        if (ReadStatements.TargetFound(command.OrganizationId, command.TargetKind, command.TargetId) is not { } statement)
        {
            var kinds = string.Join(", ", MsSqlDocumentRecordConnection.TargetKinds);
            return GenericResult<bool>.Failure(
                DocumentRecordResultCodes.ByName("DocumentLinkTargetKindUnknown"),
                connection.Connection.ScriptLogger,
                ResultDetails.Create("TargetKind", command.TargetKind, "Kinds", kinds));
        }

        return await connection.Sql.One<bool>(
            command.OrganizationId, command.TargetKind, command.TargetId, statement, Found, cancellationToken).ConfigureAwait(false);
    }

    private static IGenericResult<bool> Found(SqlDataReader reader) => GenericResult<bool>.Success(reader.GetBoolean(0));
}
