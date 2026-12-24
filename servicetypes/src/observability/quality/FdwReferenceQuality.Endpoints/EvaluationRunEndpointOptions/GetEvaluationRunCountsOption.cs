using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceQuality.Endpoints.EvaluationRunEndpointOptions;

/// <summary>The GetEvaluationRunCounts endpoint.</summary>
[WebMcpTool("get_evaluation_run_counts", "Get how many checks of data sets pass and fail by their latest runs.", ReadOnly = true)]
[TypeOption(typeof(EvaluationRunEndpoints), "GetEvaluationRunCounts")]
public class GetEvaluationRunCountsOption : EvaluationRunEndpointBase<GetEvaluationRunCountsEndpoint>
{
}
