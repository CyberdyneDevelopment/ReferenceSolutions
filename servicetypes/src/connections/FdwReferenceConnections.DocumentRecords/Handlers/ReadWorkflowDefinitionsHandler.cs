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

/// <summary>Reads the WorkflowDefinition rows in force for a tenant and, below it, an organization (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ReadWorkflowDefinitions")]
public sealed class ReadWorkflowDefinitionsHandler : DocumentRecordCommandHandlerBase<ReadWorkflowDefinitionsCommand, IReadOnlyList<IWorkflowDefinition>>
{
    /// <summary>Initializes a new instance of the <see cref="ReadWorkflowDefinitionsHandler"/> class.</summary>
    public ReadWorkflowDefinitionsHandler()
        : base("ReadWorkflowDefinitions")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IWorkflowDefinition>>> Handle(ReadWorkflowDefinitionsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IWorkflowDefinition>(
            command.TenantId, DefinitionStatements.Workflows(command.TenantId, command.OrganizationId), WorkflowDefinitionRow.From, cancellationToken);
}
