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

/// <summary>Reads the WorkflowStageDefinition rows in force for a tenant and, below it, an organization (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ReadWorkflowStageDefinitions")]
public sealed class ReadWorkflowStageDefinitionsHandler : DocumentRecordCommandHandlerBase<ReadWorkflowStageDefinitionsCommand, IReadOnlyList<IWorkflowStageDefinition>>
{
    /// <summary>Initializes a new instance of the <see cref="ReadWorkflowStageDefinitionsHandler"/> class.</summary>
    public ReadWorkflowStageDefinitionsHandler()
        : base("ReadWorkflowStageDefinitions")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IWorkflowStageDefinition>>> Handle(ReadWorkflowStageDefinitionsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IWorkflowStageDefinition>(
            command.TenantId, DefinitionStatements.WorkflowStages(command.TenantId, command.OrganizationId), reader => WorkflowStageDefinitionRow.From(reader, connection.Logger), cancellationToken);
}
