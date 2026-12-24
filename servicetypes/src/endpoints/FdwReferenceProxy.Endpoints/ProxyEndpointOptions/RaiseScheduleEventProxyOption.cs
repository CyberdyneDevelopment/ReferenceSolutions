using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

/// <summary>The RaiseScheduleEventProxy endpoint (FDW-8220).</summary>
[WebMcpTool("raise_schedule_event_proxy", "Raise a schedule event (proxy)")]
[TypeOption(typeof(ProxyEndpoints), "RaiseScheduleEventProxy")]
public class RaiseScheduleEventProxyOption : ProxyEndpointBase<RaiseScheduleEventProxyEndpoint>
{
}
