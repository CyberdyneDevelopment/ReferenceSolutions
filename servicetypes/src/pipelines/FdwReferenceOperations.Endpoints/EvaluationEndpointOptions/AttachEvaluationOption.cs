using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The AttachEvaluation endpoint.</summary>
[WebMcpTool("attach_evaluation", "Attach evaluation.")]
[TypeOption(typeof(EvaluationEndpoints), "AttachEvaluation")]
public class AttachEvaluationOption : EvaluationEndpointBase<AttachEvaluationEndpoint>
{
}
