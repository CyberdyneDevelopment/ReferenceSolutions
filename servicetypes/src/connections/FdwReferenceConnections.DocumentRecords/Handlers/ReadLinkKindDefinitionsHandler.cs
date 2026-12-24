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

/// <summary>Reads the link kind definitions.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ReadLinkKindDefinitions")]
public sealed class ReadLinkKindDefinitionsHandler : DocumentRecordCommandHandlerBase<ReadLinkKindDefinitionsCommand, IReadOnlyList<ILinkKindDefinition>>
{
    /// <summary>Initializes a new instance of the <see cref="ReadLinkKindDefinitionsHandler"/> class.</summary>
    public ReadLinkKindDefinitionsHandler()
        : base("ReadLinkKindDefinitions")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<ILinkKindDefinition>>> Handle(ReadLinkKindDefinitionsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<ILinkKindDefinition>(
            command.TenantId, DefinitionStatements.LinkKinds(command.TenantId, command.OrganizationId), LinkKindDefinitionRow.From, cancellationToken);
}
