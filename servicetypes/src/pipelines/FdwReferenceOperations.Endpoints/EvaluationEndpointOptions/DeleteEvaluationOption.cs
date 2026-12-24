using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The DeleteEvaluation endpoint.</summary>
[WebMcpTool("delete_evaluation", "Delete evaluation.")]
[TypeOption(typeof(EvaluationEndpoints), "DeleteEvaluation")]
public class DeleteEvaluationOption : EvaluationEndpointBase<DeleteEvaluationEndpoint>
{
}
