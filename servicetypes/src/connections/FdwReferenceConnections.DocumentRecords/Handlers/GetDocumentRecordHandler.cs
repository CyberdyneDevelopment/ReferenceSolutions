using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Reads one document.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "GetDocumentRecord")]
public sealed class GetDocumentRecordHandler : DocumentRecordCommandHandlerBase<GetDocumentRecordCommand, IDocumentRecord>
{
    /// <summary>Initializes a new instance of the <see cref="GetDocumentRecordHandler"/> class.</summary>
    public GetDocumentRecordHandler()
        : base("GetDocumentRecord")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IDocumentRecord>> Handle(GetDocumentRecordCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.One<IDocumentRecord>(
            command.OrganizationId, "Document", command.Id, ReadStatements.Document(command.OrganizationId, command.Id), DocumentRecordRow.From, cancellationToken);
}
