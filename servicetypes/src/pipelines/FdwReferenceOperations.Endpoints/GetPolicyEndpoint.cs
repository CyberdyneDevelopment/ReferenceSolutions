using Fdw.Operations.Endpoints.Policies;
using Fdw.Operations.Policies;
using Microsoft.Extensions.Logging;

namespace FdwReferencePolicies.Endpoints;

/// <summary>
/// Reads a policy with its typed configuration (FDW-9493).
/// </summary>
public sealed class GetPolicyEndpoint : GetPolicyEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GetPolicyEndpoint"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="policies">The policies.</param>
    public GetPolicyEndpoint(ILogger<GetPolicyEndpointBase> logger, IPolicyConfigurationProvider policies)
        : base(logger, policies) { }
}
