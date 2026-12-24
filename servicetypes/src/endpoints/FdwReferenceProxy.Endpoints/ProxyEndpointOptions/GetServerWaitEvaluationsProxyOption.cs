using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

[WebMcpTool("get_server_wait_evaluations_proxy", "Read the evaluations on waiting runs the server states (proxy)", ReadOnly = true)]
[TypeOption(typeof(ProxyEndpoints), "GetServerWaitEvaluationsProxy")]
public class GetServerWaitEvaluationsProxyOption : ProxyEndpointBase<GetServerWaitEvaluationsProxyEndpoint>
{
}
