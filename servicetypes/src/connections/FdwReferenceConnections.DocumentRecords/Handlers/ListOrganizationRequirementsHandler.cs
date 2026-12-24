using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Answers the ListOrganizationRequirements command (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListOrganizationRequirements")]
public sealed class ListOrganizationRequirementsHandler : DocumentRecordCommandHandlerBase<ListOrganizationRequirementsCommand, IReadOnlyList<IRecordRequirement>>
{
    /// <summary>Initializes a new instance of the <see cref="ListOrganizationRequirementsHandler"/> class.</summary>
    public ListOrganizationRequirementsHandler()
        : base("ListOrganizationRequirements")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IRecordRequirement>>> Handle(ListOrganizationRequirementsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IRecordRequirement>(command.OrganizationId, ReadStatements.OrganizationRequirements(command.OrganizationId, command.Statuses, command.DueOnOrBefore, command.Skip, command.Take), RecordRequirementRow.From, cancellationToken);
}
