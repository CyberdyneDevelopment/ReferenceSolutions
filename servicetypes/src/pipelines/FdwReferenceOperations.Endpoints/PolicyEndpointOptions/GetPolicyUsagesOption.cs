using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePolicies.Endpoints.PolicyEndpointOptions;

/// <summary>The GetPolicyUsages endpoint.</summary>
[WebMcpTool("get_policy_usages", "Get policy usages.")]
[TypeOption(typeof(PolicyEndpoints), "GetPolicyUsages")]
public class GetPolicyUsagesOption : PolicyEndpointBase<GetPolicyUsagesEndpoint>
{
}
