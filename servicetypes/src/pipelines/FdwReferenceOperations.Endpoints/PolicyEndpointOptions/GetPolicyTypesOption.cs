using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePolicies.Endpoints.PolicyEndpointOptions;

/// <summary>The GetPolicyTypes endpoint.</summary>
[WebMcpTool("get_policy_types", "Get policy types.")]
[TypeOption(typeof(PolicyEndpoints), "GetPolicyTypes")]
public class GetPolicyTypesOption : PolicyEndpointBase<GetPolicyTypesEndpoint>
{
}
