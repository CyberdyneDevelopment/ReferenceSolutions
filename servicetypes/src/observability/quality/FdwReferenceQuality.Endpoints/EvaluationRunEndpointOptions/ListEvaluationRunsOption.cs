using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceQuality.Endpoints.EvaluationRunEndpointOptions;

/// <summary>The ListEvaluationRuns endpoint.</summary>
[WebMcpTool("list_evaluation_runs", "List the recorded runs of an evaluation, newest first.", ReadOnly = true)]
[TypeOption(typeof(EvaluationRunEndpoints), "ListEvaluationRuns")]
public class ListEvaluationRunsOption : EvaluationRunEndpointBase<ListEvaluationRunsEndpoint>
{
}
