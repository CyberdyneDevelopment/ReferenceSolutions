using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceQuality.Endpoints.EvaluationRunEndpointOptions;

/// <summary>The ListLatestSubjectEvaluationRuns endpoint.</summary>
[WebMcpTool("list_latest_subject_evaluation_runs", "List the latest recorded run of each of a data set's evaluations.", ReadOnly = true)]
[TypeOption(typeof(EvaluationRunEndpoints), "ListLatestSubjectEvaluationRuns")]
public class ListLatestSubjectEvaluationRunsOption : EvaluationRunEndpointBase<ListLatestSubjectEvaluationRunsEndpoint>
{
}
