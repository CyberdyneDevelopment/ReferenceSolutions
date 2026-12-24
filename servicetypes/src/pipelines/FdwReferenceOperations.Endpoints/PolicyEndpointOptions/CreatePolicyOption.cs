using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePolicies.Endpoints.PolicyEndpointOptions;

/// <summary>The CreatePolicy endpoint.</summary>
[WebMcpTool("create_policy", "Create policy.")]
[TypeOption(typeof(PolicyEndpoints), "CreatePolicy")]
public class CreatePolicyOption : PolicyEndpointBase<CreatePolicyEndpoint>
{
}
