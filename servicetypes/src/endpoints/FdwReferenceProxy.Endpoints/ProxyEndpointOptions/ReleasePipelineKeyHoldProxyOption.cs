using Fdw.Collections.Attributes;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

/// <summary>The ReleasePipelineKeyHoldProxy endpoint.</summary>
[TypeOption(typeof(ProxyEndpoints), "ReleasePipelineKeyHoldProxy")]
public class ReleasePipelineKeyHoldProxyOption : ProxyEndpointBase<ReleasePipelineKeyHoldProxyEndpoint>
{
}
