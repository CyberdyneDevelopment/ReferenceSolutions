using System;
using Fdw.Operations.Abstractions.Policies;
using Fdw.Operations.Endpoints.Policies;

namespace FdwReferencePolicies.Endpoints;

/// <summary>
/// Releases a policy's open holds, recording the caller (FDW-9493).
/// </summary>
public sealed class ReleasePolicyEndpoint : ReleasePolicyEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ReleasePolicyEndpoint"/> class.
    /// </summary>
    /// <param name="holds">The holds.</param>
    /// <param name="time">The clock the release is stamped with.</param>
    public ReleasePolicyEndpoint(IPolicyHolds holds, TimeProvider time)
        : base(holds, time) { }
}
