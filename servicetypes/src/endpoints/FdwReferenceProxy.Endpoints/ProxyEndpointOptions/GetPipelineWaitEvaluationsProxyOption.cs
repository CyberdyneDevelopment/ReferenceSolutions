using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

[WebMcpTool("get_pipeline_wait_evaluations_proxy", "Read the evaluations on waiting runs a pipeline states (proxy)", ReadOnly = true)]
[TypeOption(typeof(ProxyEndpoints), "GetPipelineWaitEvaluationsProxy")]
public class GetPipelineWaitEvaluationsProxyOption : ProxyEndpointBase<GetPipelineWaitEvaluationsProxyEndpoint>
{
}
