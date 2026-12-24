using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePolicies.Endpoints.PolicyEndpointOptions;

/// <summary>The GetPolicy endpoint.</summary>
[WebMcpTool("get_policy", "Get policy.")]
[TypeOption(typeof(PolicyEndpoints), "GetPolicy")]
public class GetPolicyOption : PolicyEndpointBase<GetPolicyEndpoint>
{
}
