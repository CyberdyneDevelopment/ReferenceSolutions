using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePolicies.Endpoints.PolicyEndpointOptions;

/// <summary>The ListPolicies endpoint.</summary>
[WebMcpTool("list_policies", "List policies.")]
[TypeOption(typeof(PolicyEndpoints), "ListPolicies")]
public class ListPoliciesOption : PolicyEndpointBase<ListPoliciesEndpoint>
{
}
