using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The GetEvaluationSubjectKinds endpoint.</summary>
[WebMcpTool("get_evaluation_subject_kinds", "Get the kinds of subject an evaluation is attached to.", ReadOnly = true)]
[TypeOption(typeof(EvaluationEndpoints), "GetEvaluationSubjectKinds")]
public class GetEvaluationSubjectKindsOption : EvaluationEndpointBase<GetEvaluationSubjectKindsEndpoint>
{
}
