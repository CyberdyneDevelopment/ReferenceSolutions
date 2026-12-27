using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Starts the organization's records at revision 1, or refuses when they were already started.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "StartOrganizationRevision")]
public sealed class StartOrganizationRevisionHandler : DocumentRecordCommandHandlerBase<StartOrganizationRevisionCommand, IOrganizationRevision>
{
    private const string NoRevision = "none";

    /// <summary>Initializes a new instance of the <see cref="StartOrganizationRevisionHandler"/> class.</summary>
    public StartOrganizationRevisionHandler()
        : base("StartOrganizationRevision")
    {
    }

    /// <inheritdoc/>
    protected override async Task<IGenericResult<IOrganizationRevision>> Handle(StartOrganizationRevisionCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken)
    {
        var organizationId = command.OrganizationId;
        var started = await connection.Sql.Unrevised(
            command.CommandType, organizationId, WriteStatements.StartRevision(organizationId, command.TenantId), cancellationToken).ConfigureAwait(false);
        if (started.IsFailure)
            return started.ToNewResult<IOrganizationRevision>();

        if (started.Value == 1)
            return GenericResult<IOrganizationRevision>.Success(new OrganizationRevisionRow(organizationId, 1));

        var stored = await connection.Sql.One<IOrganizationRevision>(
            organizationId, "OrganizationRevision", organizationId, ReadStatements.Revision(organizationId), OrganizationRevisionRow.From, cancellationToken).ConfigureAwait(false);
        if (!stored.IsSuccess || stored.Value is not { } current)
            return stored;

        return connection.Sql.Conflict<IOrganizationRevision>(organizationId, current.Revision.ToString(CultureInfo.InvariantCulture), NoRevision);
    }
}
