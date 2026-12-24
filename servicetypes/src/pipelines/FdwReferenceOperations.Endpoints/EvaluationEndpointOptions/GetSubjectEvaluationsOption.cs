using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The GetSubjectEvaluations endpoint.</summary>
[WebMcpTool("get_subject_evaluations", "Get subject evaluations.", ReadOnly = true)]
[TypeOption(typeof(EvaluationEndpoints), "GetSubjectEvaluations")]
public class GetSubjectEvaluationsOption : EvaluationEndpointBase<GetSubjectEvaluationsEndpoint>
{
}
