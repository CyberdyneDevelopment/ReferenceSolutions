using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

[WebMcpTool("put_server_wait_evaluations_proxy", "State the evaluations on waiting runs the server states (proxy)")]
[TypeOption(typeof(ProxyEndpoints), "PutServerWaitEvaluationsProxy")]
public class PutServerWaitEvaluationsProxyOption : ProxyEndpointBase<PutServerWaitEvaluationsProxyEndpoint>
{
}
