using Fdw.Collections.Attributes;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

/// <summary>The RemovePipelineOfferProxy endpoint.</summary>
[TypeOption(typeof(ProxyEndpoints), "RemovePipelineOfferProxy")]
public class RemovePipelineOfferProxyOption : ProxyEndpointBase<RemovePipelineOfferProxyEndpoint>
{
}
