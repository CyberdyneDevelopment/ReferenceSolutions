using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

[WebMcpTool("put_pipeline_wait_evaluations_proxy", "State the evaluations on waiting runs a pipeline states (proxy)")]
[TypeOption(typeof(ProxyEndpoints), "PutPipelineWaitEvaluationsProxy")]
public class PutPipelineWaitEvaluationsProxyOption : ProxyEndpointBase<PutPipelineWaitEvaluationsProxyEndpoint>
{
}
