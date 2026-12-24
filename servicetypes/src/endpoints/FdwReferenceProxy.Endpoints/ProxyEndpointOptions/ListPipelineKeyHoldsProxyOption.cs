using Fdw.Collections.Attributes;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

/// <summary>The ListPipelineKeyHoldsProxy endpoint.</summary>
[TypeOption(typeof(ProxyEndpoints), "ListPipelineKeyHoldsProxy")]
public class ListPipelineKeyHoldsProxyOption : ProxyEndpointBase<ListPipelineKeyHoldsProxyEndpoint>
{
}
