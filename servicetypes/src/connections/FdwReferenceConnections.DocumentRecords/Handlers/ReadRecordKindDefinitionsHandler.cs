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
[TypeOption(typeof(DocumentRecordCommandHandlers), "ReadRecordKindDefinitions")]
public sealed class ReadRecordKindDefinitionsHandler : DocumentRecordCommandHandlerBase<ReadRecordKindDefinitionsCommand, IReadOnlyList<IRecordKindDefinition>>
{
    /// <summary>Initializes a new instance of the <see cref="ReadRecordKindDefinitionsHandler"/> class.</summary>
    public ReadRecordKindDefinitionsHandler()
        : base("ReadRecordKindDefinitions")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IRecordKindDefinition>>> Handle(ReadRecordKindDefinitionsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IRecordKindDefinition>(
            command.TenantId, DefinitionStatements.RecordKinds(command.TenantId, command.OrganizationId), RecordKindDefinitionRow.From, cancellationToken);
}
