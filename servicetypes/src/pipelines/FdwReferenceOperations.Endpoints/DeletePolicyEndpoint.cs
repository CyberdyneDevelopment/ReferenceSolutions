using Fdw.Operations;
using Fdw.Operations.Endpoints.Policies;
using Fdw.Operations.Policies;
using Microsoft.Extensions.Logging;

namespace FdwReferencePolicies.Endpoints;

/// <summary>
/// Deletes a policy, refused while an evaluation's rule refers to it (FDW-9493).
/// </summary>
public sealed class DeletePolicyEndpoint : DeletePolicyEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeletePolicyEndpoint"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="policies">The policies.</param>
    /// <param name="evaluations">The evaluations whose rules may refer to it.</param>
    public DeletePolicyEndpoint(ILogger<DeletePolicyEndpointBase> logger, IPolicyConfigurationProvider policies, IEvaluationConfigurationProvider evaluations)
        : base(logger, policies, evaluations) { }
}
