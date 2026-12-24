using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The SetEvaluationEnabled endpoint.</summary>
[WebMcpTool("set_evaluation_enabled", "Turn an evaluation on or off.")]
[TypeOption(typeof(EvaluationEndpoints), "SetEvaluationEnabled")]
public class SetEvaluationEnabledOption : EvaluationEndpointBase<SetEvaluationEnabledEndpoint>
{
}
