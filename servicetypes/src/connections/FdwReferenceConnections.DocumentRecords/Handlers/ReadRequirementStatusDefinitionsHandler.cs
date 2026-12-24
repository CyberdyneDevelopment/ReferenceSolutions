using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Reads the record kind definitions.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ReadRequirementStatusDefinitions")]
public sealed class ReadRequirementStatusDefinitionsHandler : DocumentRecordCommandHandlerBase<ReadRequirementStatusDefinitionsCommand, IReadOnlyList<IRequirementStatusDefinition>>
{
    /// <summary>Initializes a new instance of the <see cref="ReadRequirementStatusDefinitionsHandler"/> class.</summary>
    public ReadRequirementStatusDefinitionsHandler()
        : base("ReadRequirementStatusDefinitions")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IRequirementStatusDefinition>>> Handle(ReadRequirementStatusDefinitionsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IRequirementStatusDefinition>(
            command.TenantId, DefinitionStatements.RequirementStatuses(command.TenantId, command.OrganizationId), RequirementStatusDefinitionRow.From, cancellationToken);
}
