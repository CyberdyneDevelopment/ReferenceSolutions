using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The GetEvaluation endpoint.</summary>
[WebMcpTool("get_evaluation", "Get evaluation.", ReadOnly = true)]
[TypeOption(typeof(EvaluationEndpoints), "GetEvaluation")]
public class GetEvaluationOption : EvaluationEndpointBase<GetEvaluationEndpoint>
{
}
