using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

[WebMcpTool("put_server_wait_evaluations", "State the evaluations on waiting runs the server states.")]
[TypeOption(typeof(PipelineEndpoints), "PutServerWaitEvaluations")]
public class PutServerWaitEvaluationsOption : PipelineEndpointBase<PutServerWaitEvaluationsEndpoint>
{
}
