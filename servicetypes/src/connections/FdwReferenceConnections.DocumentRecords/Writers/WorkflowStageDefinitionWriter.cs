using Fdw.Collections.Attributes;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>Saves and removes the workflow stages (FDW-9096).</summary>
[TypeOption(typeof(DocumentDefinitionWriters), "WorkflowStage")]
public sealed class WorkflowStageDefinitionWriter : DocumentDefinitionWriterBase
{
    /// <summary>Initializes a new instance of the <see cref="WorkflowStageDefinitionWriter"/> class.</summary>
    public WorkflowStageDefinitionWriter()
        : base(DefinitionKinds.WorkflowStage, "doc.WorkflowStageDefinition")
    {
    }

    /// <inheritdoc/>
    public override IGenericResult<DefinitionWrite> Fill(IScopedDefinition definition, DefinitionWrite write, MsSqlDocumentRecordConnection connection)
    {
        if (definition is not IWorkflowStageDefinition stated)
            return WrongType(definition, "IWorkflowStageDefinition", connection);

        if (string.IsNullOrWhiteSpace(stated.Name))
            return Blank(definition, "Name", connection);

        return Done(write.Column("Name", stated.Name)
            .Column("DocumentType", stated.DocumentType)
            .Column("StageOrder", stated.Order)
            .Column("Workflow", stated.Workflow)
            .Column("DaysAllowed", stated.DaysAllowed)
            .Principal("ApprovedByKind", "ApprovedByValue", stated.ApprovedBy)
            .Column("Marks", stated.Marks));
    }
}
