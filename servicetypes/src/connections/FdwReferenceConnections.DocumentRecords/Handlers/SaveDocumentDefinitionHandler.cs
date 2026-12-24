using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Writers;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Saves a definition in its tenant, at the level its ids say, with its child lists, in one transaction (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "SaveDocumentDefinition")]
public sealed class SaveDocumentDefinitionHandler : DocumentRecordCommandHandlerBase<SaveDocumentDefinitionCommand, bool>
{
    /// <summary>Initializes a new instance of the <see cref="SaveDocumentDefinitionHandler"/> class.</summary>
    public SaveDocumentDefinitionHandler()
        : base("SaveDocumentDefinition")
    {
    }

    /// <inheritdoc/>
    protected override async Task<IGenericResult<bool>> Handle(SaveDocumentDefinitionCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken)
    {
        if (command.Definition is not { } definition)
            return connection.PartMissing<bool>(command.CommandType, "definition");

        var writer = DocumentDefinitionWriters.ByName(command.Kind);
        if (ReferenceEquals(writer, DocumentDefinitionWriters.NotFound))
            return connection.DefinitionKindUnknown<bool>(command.Kind, string.Join(", ", DocumentDefinitionWriters.All().Select(known => known.Name)));

        if (definition.TenantId is not { } tenantId)
            return connection.DefinitionRefused<bool>(command.Kind, definition.Code, "a definition is saved in a tenant and it states none");

        var statements = writer.Save(definition, tenantId, connection);
        if (statements.IsFailure || statements.Value is not { } built)
            return statements.ToNewResult<bool>();

        var saved = await connection.Sql.Unrevised(command.CommandType, tenantId, built, cancellationToken).ConfigureAwait(false);
        return saved.IsFailure
            ? saved.ToNewResult<bool>()
            : GenericResult<bool>.Success(true);
    }
}
