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

/// <summary>Answers the ListRequirementsByStatus command (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListRequirementsByStatus")]
public sealed class ListRequirementsByStatusHandler : DocumentRecordCommandHandlerBase<ListRequirementsByStatusCommand, IReadOnlyList<IRecordRequirement>>
{
    /// <summary>Initializes a new instance of the <see cref="ListRequirementsByStatusHandler"/> class.</summary>
    public ListRequirementsByStatusHandler()
        : base("ListRequirementsByStatus")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IRecordRequirement>>> Handle(ListRequirementsByStatusCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IRecordRequirement>(command.OrganizationId, ReadStatements.RequirementsByStatus(command.OrganizationId, command.Status), RecordRequirementRow.From, cancellationToken);
}
