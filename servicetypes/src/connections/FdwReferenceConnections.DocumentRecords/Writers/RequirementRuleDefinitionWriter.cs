using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>Saves and removes the requirement rules (FDW-9096).</summary>
[TypeOption(typeof(DocumentDefinitionWriters), "RequirementRule")]
public sealed class RequirementRuleDefinitionWriter : DocumentDefinitionWriterBase
{
    /// <summary>Initializes a new instance of the <see cref="RequirementRuleDefinitionWriter"/> class.</summary>
    public RequirementRuleDefinitionWriter()
        : base(DefinitionKinds.RequirementRule, "doc.RequirementRuleDefinition")
    {
    }

    /// <inheritdoc/>
    public override IGenericResult<DefinitionWrite> Fill(IScopedDefinition definition, DefinitionWrite write, MsSqlDocumentRecordConnection connection)
    {
        if (definition is not IRequirementRuleDefinition stated)
            return WrongType(definition, "IRequirementRuleDefinition", connection);

        if (string.IsNullOrWhiteSpace(stated.Name))
            return Blank(definition, "Name", connection);

        return Done(write.Column("Name", stated.Name)
            .Column("RecordKind", stated.RecordKind)
            .Column("ExpectedDocumentType", stated.ExpectedDocumentType)
            .Principal("AssigneeKind", "AssigneeValue", stated.Assignee)
            .Column("DueDays", stated.DueDays)
            .Column("OpensAfter", stated.OpensAfter));
    }
}
