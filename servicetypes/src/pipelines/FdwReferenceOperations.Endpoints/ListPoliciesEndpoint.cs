using Fdw.Operations.Endpoints.Policies;
using Fdw.Operations.Policies;
using Microsoft.Extensions.Logging;

namespace FdwReferencePolicies.Endpoints;

/// <summary>
/// Lists the policies, or with <c>forEvaluationType</c> only those whose type can act on that evaluation type's subject (FDW-9493).
/// </summary>
public sealed class ListPoliciesEndpoint : ListPoliciesEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ListPoliciesEndpoint"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="policies">The policies.</param>
    public ListPoliciesEndpoint(ILogger<ListPoliciesEndpointBase> logger, IPolicyConfigurationProvider policies)
        : base(logger, policies) { }
}
