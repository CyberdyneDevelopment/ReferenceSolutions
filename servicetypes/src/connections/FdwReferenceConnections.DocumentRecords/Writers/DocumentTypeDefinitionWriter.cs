using System.Linq;
using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>Saves and removes the document types, with their attributes and copy rules (FDW-9096).</summary>
[TypeOption(typeof(DocumentDefinitionWriters), "DocumentType")]
public sealed class DocumentTypeDefinitionWriter : DocumentDefinitionWriterBase
{
    /// <summary>Initializes a new instance of the <see cref="DocumentTypeDefinitionWriter"/> class.</summary>
    public DocumentTypeDefinitionWriter()
        : base(DefinitionKinds.DocumentType, "doc.DocumentTypeDefinition", ("doc.DocumentTypeAttribute", "DocumentTypeDefinitionId"), ("doc.DocumentTypeCopyRule", "DocumentTypeDefinitionId"))
    {
    }

    /// <inheritdoc/>
    public override IGenericResult<DefinitionWrite> Fill(IScopedDefinition definition, DefinitionWrite write, MsSqlDocumentRecordConnection connection)
    {
        if (definition is not IDocumentTypeDefinition stated)
            return WrongType(definition, "IDocumentTypeDefinition", connection);

        if (string.IsNullOrWhiteSpace(stated.Name))
            return Blank(definition, "Name", connection);

        return Done(write.Column("Name", stated.Name)
            .Column("Description", stated.Description)
            .Column("Workflow", stated.Workflow)
            .Principal("CustodianKind", "CustodianValue", stated.Custodian)
            .Column("Classification", stated.Classification)
            .Column("HideAfterRecordedDays", stated.HideAfterRecordedDays)
            .Column("PurgeAfterHiddenDays", stated.PurgeAfterHiddenDays)
            .Column("SettingsJson", stated.SettingsJson)
            .Children(
                "doc.DocumentTypeAttribute",
                "DocumentTypeDefinitionId",
                ["AttributeCode", "Required", "Searchable"],
                [.. stated.Attributes.Select(attribute => new object?[] { attribute.AttributeCode, attribute.Required, attribute.Searchable })])
            .Children(
                "doc.DocumentTypeCopyRule",
                "DocumentTypeDefinitionId",
                ["FromRecordAttribute", "ToDocumentAttribute"],
                [.. stated.CopyRules.Select(rule => new object?[] { rule.FromRecordAttribute, rule.ToDocumentAttribute })]));
    }
}
