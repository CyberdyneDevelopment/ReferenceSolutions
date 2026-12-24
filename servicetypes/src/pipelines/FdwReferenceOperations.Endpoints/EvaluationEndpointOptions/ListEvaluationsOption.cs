using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The ListEvaluations endpoint.</summary>
[WebMcpTool("list_evaluations", "List evaluations.", ReadOnly = true)]
[TypeOption(typeof(EvaluationEndpoints), "ListEvaluations")]
public class ListEvaluationsOption : EvaluationEndpointBase<ListEvaluationsEndpoint>
{
}
