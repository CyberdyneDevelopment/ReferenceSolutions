using Fdw.Operations;
using Fdw.Operations.Endpoints.Policies;

namespace FdwReferencePolicies.Endpoints;

/// <summary>
/// Lists the evaluations and rules that refer to a policy (FDW-9493).
/// </summary>
public sealed class GetPolicyUsagesEndpoint : GetPolicyUsagesEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GetPolicyUsagesEndpoint"/> class.
    /// </summary>
    /// <param name="evaluations">The evaluations.</param>
    public GetPolicyUsagesEndpoint(IEvaluationConfigurationProvider evaluations)
        : base(evaluations) { }
}
