using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceQuality.Endpoints.EvaluationRunEndpointOptions;

/// <summary>The RunSubjectEvaluations endpoint.</summary>
[WebMcpTool("run_subject_evaluations", "Run every evaluation of a data set and record each run.")]
[TypeOption(typeof(EvaluationRunEndpoints), "RunSubjectEvaluations")]
public class RunSubjectEvaluationsOption : EvaluationRunEndpointBase<RunSubjectEvaluationsEndpoint>
{
}
