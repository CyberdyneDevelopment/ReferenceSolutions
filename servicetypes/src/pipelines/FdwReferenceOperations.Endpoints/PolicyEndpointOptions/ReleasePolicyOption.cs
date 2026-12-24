using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePolicies.Endpoints.PolicyEndpointOptions;

/// <summary>The ReleasePolicy endpoint.</summary>
[WebMcpTool("release_policy", "Release policy.")]
[TypeOption(typeof(PolicyEndpoints), "ReleasePolicy")]
public class ReleasePolicyOption : PolicyEndpointBase<ReleasePolicyEndpoint>
{
}
