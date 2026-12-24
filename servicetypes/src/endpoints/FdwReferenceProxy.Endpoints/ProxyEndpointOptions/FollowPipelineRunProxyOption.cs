using Fdw.Collections.Attributes;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

/// <summary>The FollowPipelineRunProxy endpoint.</summary>
[TypeOption(typeof(ProxyEndpoints), "FollowPipelineRunProxy")]
public class FollowPipelineRunProxyOption : ProxyEndpointBase<FollowPipelineRunProxyEndpoint>
{
}
