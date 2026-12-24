using Fdw.Operations.Endpoints.Policies;
using Fdw.Operations.Policies;
using Microsoft.Extensions.Logging;

namespace FdwReferencePolicies.Endpoints;

/// <summary>
/// Creates a policy of a type, its configuration validated by the type's validator (FDW-9493).
/// </summary>
public sealed class CreatePolicyEndpoint : CreatePolicyEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreatePolicyEndpoint"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="policies">The policies.</param>
    public CreatePolicyEndpoint(ILogger<CreatePolicyEndpointBase> logger, IPolicyConfigurationProvider policies)
        : base(logger, policies) { }
}
