using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The DetachEvaluation endpoint.</summary>
[WebMcpTool("detach_evaluation", "Detach evaluation.")]
[TypeOption(typeof(EvaluationEndpoints), "DetachEvaluation")]
public class DetachEvaluationOption : EvaluationEndpointBase<DetachEvaluationEndpoint>
{
}
