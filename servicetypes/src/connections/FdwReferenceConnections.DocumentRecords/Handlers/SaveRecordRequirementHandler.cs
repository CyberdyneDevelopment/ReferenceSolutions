using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Saves a record requirement and raises the organization's revision.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "SaveRecordRequirement")]
public sealed class SaveRecordRequirementHandler : DocumentRecordCommandHandlerBase<SaveRecordRequirementCommand, long>
{
    /// <summary>Initializes a new instance of the <see cref="SaveRecordRequirementHandler"/> class.</summary>
    public SaveRecordRequirementHandler()
        : base("SaveRecordRequirement")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<long>> Handle(SaveRecordRequirementCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        command.Requirement is { } requirement
            ? connection.Sql.Revised(command.CommandType, command.OrganizationId, command.ExpectedRevision, WriteStatements.SaveRequirement(command.OrganizationId, requirement), cancellationToken)
            : Task.FromResult(connection.PartMissing<long>(command.CommandType, "requirement"));
}
