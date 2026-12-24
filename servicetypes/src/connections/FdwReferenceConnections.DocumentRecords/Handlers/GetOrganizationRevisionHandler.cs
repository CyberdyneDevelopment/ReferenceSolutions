using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Reads the revision of an organization.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "GetOrganizationRevision")]
public sealed class GetOrganizationRevisionHandler : DocumentRecordCommandHandlerBase<GetOrganizationRevisionCommand, IOrganizationRevision>
{
    /// <summary>Initializes a new instance of the <see cref="GetOrganizationRevisionHandler"/> class.</summary>
    public GetOrganizationRevisionHandler()
        : base("GetOrganizationRevision")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IOrganizationRevision>> Handle(GetOrganizationRevisionCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.One<IOrganizationRevision>(
            command.OrganizationId, "OrganizationRevision", command.OrganizationId, ReadStatements.Revision(command.OrganizationId), OrganizationRevisionRow.From, cancellationToken);
}
