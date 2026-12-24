using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>Saves and removes the kinds of record node (FDW-9096).</summary>
[TypeOption(typeof(DocumentDefinitionWriters), "RecordKind")]
public sealed class RecordKindDefinitionWriter : DocumentDefinitionWriterBase
{
    /// <summary>Initializes a new instance of the <see cref="RecordKindDefinitionWriter"/> class.</summary>
    public RecordKindDefinitionWriter()
        : base(DefinitionKinds.RecordKind, "doc.RecordKindDefinition")
    {
    }

    /// <inheritdoc/>
    public override IGenericResult<DefinitionWrite> Fill(IScopedDefinition definition, DefinitionWrite write, MsSqlDocumentRecordConnection connection)
    {
        if (definition is not IRecordKindDefinition stated)
            return WrongType(definition, "IRecordKindDefinition", connection);

        if (string.IsNullOrWhiteSpace(stated.Name))
            return Blank(definition, "Name", connection);

        return Done(write.Column("Name", stated.Name));
    }
}
