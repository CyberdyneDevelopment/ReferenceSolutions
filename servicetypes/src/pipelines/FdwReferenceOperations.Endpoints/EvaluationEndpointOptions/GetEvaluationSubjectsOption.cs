using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The GetEvaluationSubjects endpoint.</summary>
[WebMcpTool("get_evaluation_subjects", "Get the subjects an evaluation is attached to.", ReadOnly = true)]
[TypeOption(typeof(EvaluationEndpoints), "GetEvaluationSubjects")]
public class GetEvaluationSubjectsOption : EvaluationEndpointBase<GetEvaluationSubjectsEndpoint>
{
}
