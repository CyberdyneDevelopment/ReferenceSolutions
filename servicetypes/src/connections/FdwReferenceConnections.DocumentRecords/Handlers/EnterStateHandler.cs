using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Records a state change and raises the organization's revision.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "EnterState")]
public sealed class EnterStateHandler : DocumentRecordCommandHandlerBase<EnterStateCommand, long>
{
    /// <summary>Initializes a new instance of the <see cref="EnterStateHandler"/> class.</summary>
    public EnterStateHandler()
        : base("EnterState")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<long>> Handle(EnterStateCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        command.Change is { } change
            ? connection.Sql.Revised(command.CommandType, command.OrganizationId, command.ExpectedRevision, WriteStatements.EnterState(command.OrganizationId, change), cancellationToken)
            : Task.FromResult(connection.PartMissing<long>(command.CommandType, "change"));
}
