using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

[WebMcpTool("get_schedule_wait_evaluations_proxy", "Read the evaluations on waiting runs a schedule states (proxy)", ReadOnly = true)]
[TypeOption(typeof(ProxyEndpoints), "GetScheduleWaitEvaluationsProxy")]
public class GetScheduleWaitEvaluationsProxyOption : ProxyEndpointBase<GetScheduleWaitEvaluationsProxyEndpoint>
{
}
