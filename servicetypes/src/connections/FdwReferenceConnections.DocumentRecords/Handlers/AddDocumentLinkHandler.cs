using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Adds a document link and raises the organization's revision.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "AddDocumentLink")]
public sealed class AddDocumentLinkHandler : DocumentRecordCommandHandlerBase<AddDocumentLinkCommand, long>
{
    /// <summary>Initializes a new instance of the <see cref="AddDocumentLinkHandler"/> class.</summary>
    public AddDocumentLinkHandler()
        : base("AddDocumentLink")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<long>> Handle(AddDocumentLinkCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        command.Link is { } link
            ? connection.Sql.Revised(command.CommandType, command.OrganizationId, command.ExpectedRevision, WriteStatements.AddLink(command.OrganizationId, link), cancellationToken)
            : Task.FromResult(connection.PartMissing<long>(command.CommandType, "link"));
}
