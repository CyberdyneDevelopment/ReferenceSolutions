using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Reads one record node.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "GetRecordNode")]
public sealed class GetRecordNodeHandler : DocumentRecordCommandHandlerBase<GetRecordNodeCommand, IRecordNode>
{
    /// <summary>Initializes a new instance of the <see cref="GetRecordNodeHandler"/> class.</summary>
    public GetRecordNodeHandler()
        : base("GetRecordNode")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IRecordNode>> Handle(GetRecordNodeCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.One<IRecordNode>(
            command.OrganizationId, "Record", command.Id, ReadStatements.Node(command.OrganizationId, command.Id), RecordNodeRow.From, cancellationToken);
}
