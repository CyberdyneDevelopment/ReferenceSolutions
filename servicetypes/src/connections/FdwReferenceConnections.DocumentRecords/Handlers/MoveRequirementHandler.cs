using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Saves a requirement and appends the event that moved it in one unit, at the revision the caller read (FDW-9096).</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "MoveRequirement")]
public sealed class MoveRequirementHandler : DocumentRecordCommandHandlerBase<MoveRequirementCommand, long>
{
    /// <summary>Initializes a new instance of the <see cref="MoveRequirementHandler"/> class.</summary>
    public MoveRequirementHandler()
        : base("MoveRequirement")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<long>> Handle(MoveRequirementCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken)
    {
        if (command.Requirement is not { } requirement)
            return Task.FromResult(connection.PartMissing<long>(command.CommandType, "requirement"));

        return command.Step is { } step
            ? connection.Sql.Revised(command.CommandType, command.OrganizationId, command.ExpectedRevision, WriteStatements.MoveRequirement(command.OrganizationId, requirement, step), cancellationToken)
            : Task.FromResult(connection.PartMissing<long>(command.CommandType, "event"));
    }
}
