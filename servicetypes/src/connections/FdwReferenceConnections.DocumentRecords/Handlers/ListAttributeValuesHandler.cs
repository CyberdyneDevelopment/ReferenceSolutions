using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>Lists the attribute values of an owner.</summary>
[TypeOption(typeof(DocumentRecordCommandHandlers), "ListAttributeValues")]
public sealed class ListAttributeValuesHandler : DocumentRecordCommandHandlerBase<ListAttributeValuesCommand, IReadOnlyList<IAttributeValue>>
{
    /// <summary>Initializes a new instance of the <see cref="ListAttributeValuesHandler"/> class.</summary>
    public ListAttributeValuesHandler()
        : base("ListAttributeValues")
    {
    }

    /// <inheritdoc/>
    protected override Task<IGenericResult<IReadOnlyList<IAttributeValue>>> Handle(ListAttributeValuesCommand command, MsSqlDocumentRecordConnection connection, CancellationToken cancellationToken) =>
        connection.Sql.Rows<IAttributeValue>(
            command.OrganizationId, ReadStatements.AttributeValues(command.OrganizationId, command.OwnerId), AttributeValueRow.From, cancellationToken);
}
