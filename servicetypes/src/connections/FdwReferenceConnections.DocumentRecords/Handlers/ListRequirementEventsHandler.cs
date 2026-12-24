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

/// <summary>Answers the ListRequirementEvents command (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListRequirementEvents")]
public sealed class ListRequirementEventsHandler : DocumentRecordCommandHandlerBase<ListRequirementEventsCommand, IReadOnlyList<IRequirementEvent>>
{
    /// <summary>Initializes a new instance of the <see cref="ListRequirementEventsHandler"/> class.</summary>
    public ListRequirementEventsHandler()
        : base("ListRequirementEvents")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IRequirementEvent>>> Handle(ListRequirementEventsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IRequirementEvent>(command.OrganizationId, ReadStatements.RequirementEvents(command.OrganizationId, command.RequirementId), RequirementEventRow.From, cancellationToken);
}
