using Fdw.Collections.Attributes;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

/// <summary>The ListPipelineOffersProxy endpoint.</summary>
[TypeOption(typeof(ProxyEndpoints), "ListPipelineOffersProxy")]
public class ListPipelineOffersProxyOption : ProxyEndpointBase<ListPipelineOffersProxyEndpoint>
{
}
