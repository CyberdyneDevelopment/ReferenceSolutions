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

/// <summary>Reads the DocumentTypeDefinition rows in force for a tenant and, below it, an organization (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ReadDocumentTypeDefinitions")]
public sealed class ReadDocumentTypeDefinitionsHandler : DocumentRecordCommandHandlerBase<ReadDocumentTypeDefinitionsCommand, IReadOnlyList<IDocumentTypeDefinition>>
{
    /// <summary>Initializes a new instance of the <see cref="ReadDocumentTypeDefinitionsHandler"/> class.</summary>
    public ReadDocumentTypeDefinitionsHandler()
        : base("ReadDocumentTypeDefinitions")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IDocumentTypeDefinition>>> Handle(ReadDocumentTypeDefinitionsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IDocumentTypeDefinition>(
            command.TenantId, DefinitionStatements.DocumentTypes(command.TenantId, command.OrganizationId), reader => DocumentTypeDefinitionRow.From(reader, connection.Logger), cancellationToken);
}
