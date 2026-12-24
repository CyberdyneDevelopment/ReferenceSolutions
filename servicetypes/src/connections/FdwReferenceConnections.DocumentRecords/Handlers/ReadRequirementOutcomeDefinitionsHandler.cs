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
[TypeOption(typeof(DocumentRecordCommandHandlers), "ReadRequirementOutcomeDefinitions")]
public sealed class ReadRequirementOutcomeDefinitionsHandler : DocumentRecordCommandHandlerBase<ReadRequirementOutcomeDefinitionsCommand, IReadOnlyList<IRequirementOutcomeDefinition>>
{
    /// <summary>Initializes a new instance of the <see cref="ReadRequirementOutcomeDefinitionsHandler"/> class.</summary>
    public ReadRequirementOutcomeDefinitionsHandler()
        : base("ReadRequirementOutcomeDefinitions")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IRequirementOutcomeDefinition>>> Handle(ReadRequirementOutcomeDefinitionsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IRequirementOutcomeDefinition>(
            command.TenantId, DefinitionStatements.RequirementOutcomes(command.TenantId, command.OrganizationId), RequirementOutcomeDefinitionRow.From, cancellationToken);
}
