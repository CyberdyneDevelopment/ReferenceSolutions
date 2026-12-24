using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Sets an attribute value and raises the organization's revision.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "SetAttributeValue")]
public sealed class SetAttributeValueHandler : DocumentRecordCommandHandlerBase<SetAttributeValueCommand, long>
{
    /// <summary>Initializes a new instance of the <see cref="SetAttributeValueHandler"/> class.</summary>
    public SetAttributeValueHandler()
        : base("SetAttributeValue")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<long>> Handle(SetAttributeValueCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        command.Value is { } value
            ? connection.Sql.Revised(command.CommandType, command.OrganizationId, command.ExpectedRevision, WriteStatements.SetAttribute(command.OrganizationId, value), cancellationToken)
            : Task.FromResult(connection.PartMissing<long>(command.CommandType, "value"));
}
