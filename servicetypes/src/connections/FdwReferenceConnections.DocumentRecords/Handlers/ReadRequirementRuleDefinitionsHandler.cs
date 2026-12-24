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

/// <summary>Reads the RequirementRuleDefinition rows in force for a tenant and, below it, an organization (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ReadRequirementRuleDefinitions")]
public sealed class ReadRequirementRuleDefinitionsHandler : DocumentRecordCommandHandlerBase<ReadRequirementRuleDefinitionsCommand, IReadOnlyList<IRequirementRuleDefinition>>
{
    /// <summary>Initializes a new instance of the <see cref="ReadRequirementRuleDefinitionsHandler"/> class.</summary>
    public ReadRequirementRuleDefinitionsHandler()
        : base("ReadRequirementRuleDefinitions")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IRequirementRuleDefinition>>> Handle(ReadRequirementRuleDefinitionsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IRequirementRuleDefinition>(
            command.TenantId, DefinitionStatements.RequirementRules(command.TenantId, command.OrganizationId), reader => RequirementRuleDefinitionRow.From(reader, connection.Logger), cancellationToken);
}
