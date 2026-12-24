using Fdw.Operations.Endpoints.Policies;
using Fdw.Operations.Policies;
using Microsoft.Extensions.Logging;

namespace FdwReferencePolicies.Endpoints;

/// <summary>
/// Replaces a policy's configuration; a changed type is refused (FDW-9493).
/// </summary>
public sealed class UpdatePolicyEndpoint : UpdatePolicyEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdatePolicyEndpoint"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="policies">The policies.</param>
    public UpdatePolicyEndpoint(ILogger<UpdatePolicyEndpointBase> logger, IPolicyConfigurationProvider policies)
        : base(logger, policies) { }
}
