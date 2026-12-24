using System;
using Fdw.Operations.Abstractions.Policies;
using Fdw.Operations.Endpoints.Policies;

namespace FdwReferencePolicies.Endpoints;

/// <summary>
/// Lists the holds and pauses policies keep open now, in the caller's reach (FDW-9493).
/// </summary>
public sealed class ListPolicyHoldsEndpoint : ListPolicyHoldsEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ListPolicyHoldsEndpoint"/> class.
    /// </summary>
    /// <param name="holds">The holds.</param>
    /// <param name="time">The clock "now" is read from.</param>
    public ListPolicyHoldsEndpoint(IPolicyHolds holds, TimeProvider time)
        : base(holds, time) { }
}
