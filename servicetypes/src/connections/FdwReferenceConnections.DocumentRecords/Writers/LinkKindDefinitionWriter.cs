using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>Saves and removes the kinds of document link (FDW-9096).</summary>
[TypeOption(typeof(DocumentDefinitionWriters), "LinkKind")]
public sealed class LinkKindDefinitionWriter : DocumentDefinitionWriterBase
{
    /// <summary>Initializes a new instance of the <see cref="LinkKindDefinitionWriter"/> class.</summary>
    public LinkKindDefinitionWriter()
        : base(DefinitionKinds.LinkKind, "doc.LinkKindDefinition")
    {
    }

    /// <inheritdoc/>
    public override IGenericResult<DefinitionWrite> Fill(IScopedDefinition definition, DefinitionWrite write, MsSqlDocumentRecordConnection connection)
    {
        if (definition is not ILinkKindDefinition stated)
            return WrongType(definition, "ILinkKindDefinition", connection);

        if (string.IsNullOrWhiteSpace(stated.Name))
            return Blank(definition, "Name", connection);

        return Done(write.Column("Name", stated.Name));
    }
}
