using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Saves a document and raises the organization's revision.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "SaveDocumentRecord")]
public sealed class SaveDocumentRecordHandler : DocumentRecordCommandHandlerBase<SaveDocumentRecordCommand, long>
{
    /// <summary>Initializes a new instance of the <see cref="SaveDocumentRecordHandler"/> class.</summary>
    public SaveDocumentRecordHandler()
        : base("SaveDocumentRecord")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<long>> Handle(SaveDocumentRecordCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        command.Document is { } document
            ? connection.Sql.Revised(command.CommandType, command.OrganizationId, command.ExpectedRevision, WriteStatements.SaveDocument(command.OrganizationId, document), cancellationToken)
            : Task.FromResult(connection.PartMissing<long>(command.CommandType, "document"));
}
