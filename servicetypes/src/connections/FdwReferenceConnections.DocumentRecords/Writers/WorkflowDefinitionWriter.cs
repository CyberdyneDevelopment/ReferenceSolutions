using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>Saves and removes the workflows (FDW-9096).</summary>
[TypeOption(typeof(DocumentDefinitionWriters), "Workflow")]
public sealed class WorkflowDefinitionWriter : DocumentDefinitionWriterBase
{
    /// <summary>Initializes a new instance of the <see cref="WorkflowDefinitionWriter"/> class.</summary>
    public WorkflowDefinitionWriter()
        : base(DefinitionKinds.Workflow, "doc.WorkflowDefinition")
    {
    }

    /// <inheritdoc/>
    public override IGenericResult<DefinitionWrite> Fill(IScopedDefinition definition, DefinitionWrite write, MsSqlDocumentRecordConnection connection)
    {
        if (definition is not IWorkflowDefinition stated)
            return WrongType(definition, "IWorkflowDefinition", connection);

        if (string.IsNullOrWhiteSpace(stated.Name))
            return Blank(definition, "Name", connection);

        return Done(write.Column("Name", stated.Name).Column("Description", stated.Description));
    }
}
