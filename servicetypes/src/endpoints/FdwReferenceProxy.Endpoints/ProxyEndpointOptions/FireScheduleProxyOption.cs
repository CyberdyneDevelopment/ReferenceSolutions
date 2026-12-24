using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

/// <summary>The FireScheduleProxy endpoint (FDW-8219).</summary>
[WebMcpTool("fire_schedule_proxy", "Fire a schedule now (proxy)")]
[TypeOption(typeof(ProxyEndpoints), "FireScheduleProxy")]
public class FireScheduleProxyOption : ProxyEndpointBase<FireScheduleProxyEndpoint>
{
}
