using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The CreateEvaluation endpoint.</summary>
[WebMcpTool("create_evaluation", "Create evaluation.")]
[TypeOption(typeof(EvaluationEndpoints), "CreateEvaluation")]
public class CreateEvaluationOption : EvaluationEndpointBase<CreateEvaluationEndpoint>
{
}
