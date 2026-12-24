using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePolicies.Endpoints.PolicyEndpointOptions;

/// <summary>The DeletePolicy endpoint.</summary>
[WebMcpTool("delete_policy", "Delete policy.")]
[TypeOption(typeof(PolicyEndpoints), "DeletePolicy")]
public class DeletePolicyOption : PolicyEndpointBase<DeletePolicyEndpoint>
{
}
