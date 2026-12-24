using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The GetEvaluationTypes endpoint.</summary>
[WebMcpTool("get_evaluation_types", "Get evaluation types.", ReadOnly = true)]
[TypeOption(typeof(EvaluationEndpoints), "GetEvaluationTypes")]
public class GetEvaluationTypesOption : EvaluationEndpointBase<GetEvaluationTypesEndpoint>
{
}
