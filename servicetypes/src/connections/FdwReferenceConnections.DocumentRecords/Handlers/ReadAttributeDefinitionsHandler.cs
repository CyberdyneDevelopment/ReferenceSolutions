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

/// <summary>Reads the AttributeDefinition rows in force for a tenant and, below it, an organization (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ReadAttributeDefinitions")]
public sealed class ReadAttributeDefinitionsHandler : DocumentRecordCommandHandlerBase<ReadAttributeDefinitionsCommand, IReadOnlyList<IAttributeDefinition>>
{
    /// <summary>Initializes a new instance of the <see cref="ReadAttributeDefinitionsHandler"/> class.</summary>
    public ReadAttributeDefinitionsHandler()
        : base("ReadAttributeDefinitions")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IAttributeDefinition>>> Handle(ReadAttributeDefinitionsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IAttributeDefinition>(
            command.TenantId, DefinitionStatements.Attributes(command.TenantId, command.OrganizationId), reader => AttributeDefinitionRow.From(reader, connection.Logger), cancellationToken);
}
