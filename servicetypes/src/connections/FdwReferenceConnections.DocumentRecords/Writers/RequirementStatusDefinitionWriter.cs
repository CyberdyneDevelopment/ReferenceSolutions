using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>Saves and removes the requirement statuses (FDW-9111).</summary>
[TypeOption(typeof(DocumentDefinitionWriters), "RequirementStatus")]
public sealed class RequirementStatusDefinitionWriter : DocumentDefinitionWriterBase
{
    /// <summary>Initializes a new instance of the <see cref="RequirementStatusDefinitionWriter"/> class.</summary>
    public RequirementStatusDefinitionWriter()
        : base(DefinitionKinds.RequirementStatus, "doc.RequirementStatusDefinition")
    {
    }

    /// <inheritdoc/>
    public override IGenericResult<DefinitionWrite> Fill(IScopedDefinition definition, DefinitionWrite write, MsSqlDocumentRecordConnection connection)
    {
        if (definition is not IRequirementStatusDefinition stated)
            return WrongType(definition, "IRequirementStatusDefinition", connection);

        if (string.IsNullOrWhiteSpace(stated.Name))
            return Blank(definition, "Name", connection);

        return Done(write.Column("Name", stated.Name));
    }
}
