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

/// <summary>Lists the requirements of a record.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListRecordRequirements")]
public sealed class ListRecordRequirementsHandler : DocumentRecordCommandHandlerBase<ListRecordRequirementsCommand, IReadOnlyList<IRecordRequirement>>
{
    /// <summary>Initializes a new instance of the <see cref="ListRecordRequirementsHandler"/> class.</summary>
    public ListRecordRequirementsHandler()
        : base("ListRecordRequirements")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IRecordRequirement>>> Handle(ListRecordRequirementsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IRecordRequirement>(
            command.OrganizationId, ReadStatements.Requirements(command.OrganizationId, command.RecordId), RecordRequirementRow.From, cancellationToken);
}
