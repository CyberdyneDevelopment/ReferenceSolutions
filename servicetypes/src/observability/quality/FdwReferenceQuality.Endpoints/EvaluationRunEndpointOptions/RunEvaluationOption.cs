using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceQuality.Endpoints.EvaluationRunEndpointOptions;

/// <summary>The RunEvaluation endpoint.</summary>
[WebMcpTool("run_evaluation", "Run an evaluation on each data set it is attached to and record each run.")]
[TypeOption(typeof(EvaluationRunEndpoints), "RunEvaluation")]
public class RunEvaluationOption : EvaluationRunEndpointBase<RunEvaluationEndpoint>
{
}
