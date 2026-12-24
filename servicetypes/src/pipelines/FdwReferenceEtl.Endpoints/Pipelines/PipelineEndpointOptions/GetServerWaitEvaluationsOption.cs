using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

[WebMcpTool("get_server_wait_evaluations", "Read the evaluations on waiting runs the server states.", ReadOnly = true)]
[TypeOption(typeof(PipelineEndpoints), "GetServerWaitEvaluations")]
public class GetServerWaitEvaluationsOption : PipelineEndpointBase<GetServerWaitEvaluationsEndpoint>
{
}
