using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePolicies.Endpoints.PolicyEndpointOptions;

/// <summary>The UpdatePolicy endpoint.</summary>
[WebMcpTool("update_policy", "Update policy.")]
[TypeOption(typeof(PolicyEndpoints), "UpdatePolicy")]
public class UpdatePolicyOption : PolicyEndpointBase<UpdatePolicyEndpoint>
{
}
