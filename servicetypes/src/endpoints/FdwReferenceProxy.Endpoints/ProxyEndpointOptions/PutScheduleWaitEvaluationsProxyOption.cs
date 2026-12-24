using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

[WebMcpTool("put_schedule_wait_evaluations_proxy", "State the evaluations on waiting runs a schedule states (proxy)")]
[TypeOption(typeof(ProxyEndpoints), "PutScheduleWaitEvaluationsProxy")]
public class PutScheduleWaitEvaluationsProxyOption : ProxyEndpointBase<PutScheduleWaitEvaluationsProxyEndpoint>
{
}
