using Fdw.Documents.Records.Abstractions.Definitions;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A point of a workflow a reminder rule starts or ends at, as stored (FDW-9096).</summary>
/// <param name="Kind">The kind of point, resolved from its stored name.</param>
/// <param name="Code">The code of the mark or stage.</param>
internal sealed record WorkflowPointValue(IWorkflowPointKind Kind, string Code) : IWorkflowPoint;
