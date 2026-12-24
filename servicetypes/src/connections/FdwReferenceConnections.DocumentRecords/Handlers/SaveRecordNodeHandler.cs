using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Saves a record node and raises the organization's revision.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "SaveRecordNode")]
public sealed class SaveRecordNodeHandler : DocumentRecordCommandHandlerBase<SaveRecordNodeCommand, long>
{
    /// <summary>Initializes a new instance of the <see cref="SaveRecordNodeHandler"/> class.</summary>
    public SaveRecordNodeHandler()
        : base("SaveRecordNode")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<long>> Handle(SaveRecordNodeCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        command.Node is { } node
            ? connection.Sql.Revised(command.CommandType, command.OrganizationId, command.ExpectedRevision, WriteStatements.SaveNode(command.OrganizationId, node), cancellationToken)
            : Task.FromResult(connection.PartMissing<long>(command.CommandType, "node"));
}
