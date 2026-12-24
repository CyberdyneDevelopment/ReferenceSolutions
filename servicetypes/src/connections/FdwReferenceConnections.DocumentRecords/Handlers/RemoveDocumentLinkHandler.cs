using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Removes a document link and raises the organization's revision.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "RemoveDocumentLink")]
public sealed class RemoveDocumentLinkHandler : DocumentRecordCommandHandlerBase<RemoveDocumentLinkCommand, long>
{
    /// <summary>Initializes a new instance of the <see cref="RemoveDocumentLinkHandler"/> class.</summary>
    public RemoveDocumentLinkHandler()
        : base("RemoveDocumentLink")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<long>> Handle(RemoveDocumentLinkCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Revised(command.CommandType, command.OrganizationId, command.ExpectedRevision, WriteStatements.RemoveLink(command.OrganizationId, command.Id), cancellationToken);
}
