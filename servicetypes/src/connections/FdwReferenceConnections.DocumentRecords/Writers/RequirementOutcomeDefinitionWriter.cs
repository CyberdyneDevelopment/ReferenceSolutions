using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>Saves and removes the requirement outcomes (FDW-9111).</summary>
[TypeOption(typeof(DocumentDefinitionWriters), "RequirementOutcome")]
public sealed class RequirementOutcomeDefinitionWriter : DocumentDefinitionWriterBase
{
    /// <summary>Initializes a new instance of the <see cref="RequirementOutcomeDefinitionWriter"/> class.</summary>
    public RequirementOutcomeDefinitionWriter()
        : base(DefinitionKinds.RequirementOutcome, "doc.RequirementOutcomeDefinition")
    {
    }

    /// <inheritdoc/>
    public override IGenericResult<DefinitionWrite> Fill(IScopedDefinition definition, DefinitionWrite write, MsSqlDocumentRecordConnection connection)
    {
        if (definition is not IRequirementOutcomeDefinition stated)
            return WrongType(definition, "IRequirementOutcomeDefinition", connection);

        if (string.IsNullOrWhiteSpace(stated.Name))
            return Blank(definition, "Name", connection);

        return Done(write.Column("Name", stated.Name));
    }
}
