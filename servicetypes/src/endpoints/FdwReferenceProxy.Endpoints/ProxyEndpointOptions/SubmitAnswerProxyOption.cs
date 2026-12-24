using Fdw.Collections.Attributes;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

/// <summary>The SubmitAnswerProxy endpoint.</summary>
[TypeOption(typeof(ProxyEndpoints), "SubmitAnswerProxy")]
public class SubmitAnswerProxyOption : ProxyEndpointBase<SubmitAnswerProxyEndpoint>
{
}
