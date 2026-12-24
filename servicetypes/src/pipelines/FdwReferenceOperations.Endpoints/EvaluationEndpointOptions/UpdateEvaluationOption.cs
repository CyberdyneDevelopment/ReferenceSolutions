using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The UpdateEvaluation endpoint.</summary>
[WebMcpTool("update_evaluation", "Replace evaluation.")]
[TypeOption(typeof(EvaluationEndpoints), "UpdateEvaluation")]
public class UpdateEvaluationOption : EvaluationEndpointBase<UpdateEvaluationEndpoint>
{
}
