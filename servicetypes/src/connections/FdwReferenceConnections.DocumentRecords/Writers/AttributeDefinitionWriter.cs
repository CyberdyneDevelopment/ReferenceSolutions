using System.Linq;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>Saves and removes the attributes, with their choices (FDW-9096).</summary>
[TypeOption(typeof(DocumentDefinitionWriters), "Attribute")]
public sealed class AttributeDefinitionWriter : DocumentDefinitionWriterBase
{
    /// <summary>Initializes a new instance of the <see cref="AttributeDefinitionWriter"/> class.</summary>
    public AttributeDefinitionWriter()
        : base(DefinitionKinds.Attribute, "doc.AttributeDefinition", ("doc.AttributeChoice", "AttributeDefinitionId"))
    {
    }

    /// <inheritdoc/>
    public override IGenericResult<DefinitionWrite> Fill(IScopedDefinition definition, DefinitionWrite write, MsSqlDocumentRecordConnection connection)
    {
        if (definition is not IAttributeDefinition stated)
            return WrongType(definition, "IAttributeDefinition", connection);

        if (string.IsNullOrWhiteSpace(stated.Name))
            return Blank(definition, "Name", connection);

        return Done(write.Column("Name", stated.Name)
            .Column("DataType", stated.DataType)
            .Column("AppliesTo", stated.AppliesTo)
            .Column("Required", stated.Required)
            .Column("Searchable", stated.Searchable)
            .Column("ChoicesFrom", stated.ChoicesFrom)
            .Children(
                "doc.AttributeChoice",
                "AttributeDefinitionId",
                ["Code", "Label"],
                [.. stated.Choices.Select(choice => new object?[] { choice.Code, choice.Label })]));
    }
}
