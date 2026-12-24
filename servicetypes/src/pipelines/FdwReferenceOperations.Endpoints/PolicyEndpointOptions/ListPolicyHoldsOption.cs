using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePolicies.Endpoints.PolicyEndpointOptions;

/// <summary>The ListPolicyHolds endpoint.</summary>
[WebMcpTool("list_policy_holds", "List policy holds.")]
[TypeOption(typeof(PolicyEndpoints), "ListPolicyHolds")]
public class ListPolicyHoldsOption : PolicyEndpointBase<ListPolicyHoldsEndpoint>
{
}
