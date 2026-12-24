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

/// <summary>Reads the ReminderRuleDefinition rows in force for a tenant and, below it, an organization (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ReadReminderRuleDefinitions")]
public sealed class ReadReminderRuleDefinitionsHandler : DocumentRecordCommandHandlerBase<ReadReminderRuleDefinitionsCommand, IReadOnlyList<IReminderRuleDefinition>>
{
    /// <summary>Initializes a new instance of the <see cref="ReadReminderRuleDefinitionsHandler"/> class.</summary>
    public ReadReminderRuleDefinitionsHandler()
        : base("ReadReminderRuleDefinitions")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IReminderRuleDefinition>>> Handle(ReadReminderRuleDefinitionsCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IReminderRuleDefinition>(
            command.TenantId, DefinitionStatements.ReminderRules(command.TenantId, command.OrganizationId), reader => ReminderRuleDefinitionRow.From(reader, connection.Logger), cancellationToken);
}
