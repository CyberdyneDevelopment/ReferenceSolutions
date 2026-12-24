using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Adds stored media to a document and raises the organization's revision.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "AddStoredMedia")]
public sealed class AddStoredMediaHandler : DocumentRecordCommandHandlerBase<AddStoredMediaCommand, long>
{
    /// <summary>Initializes a new instance of the <see cref="AddStoredMediaHandler"/> class.</summary>
    public AddStoredMediaHandler()
        : base("AddStoredMedia")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<long>> Handle(AddStoredMediaCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        command.Media is { } media
            ? connection.Sql.Revised(command.CommandType, command.OrganizationId, command.ExpectedRevision, WriteStatements.AddMedia(command.OrganizationId, media), cancellationToken)
            : Task.FromResult(connection.PartMissing<long>(command.CommandType, "media"));
}
