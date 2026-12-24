using System;
using Fdw.Web.RestEndpoints.EndpointTypeOptions;

namespace FdwReferencePolicies.Endpoints.PolicyEndpointOptions;

/// <summary>Base for an endpoint over the policies (FDW-9493).</summary>
/// <remarks>
/// Non-generic because a TypeCollection binds to one closed member base and an open generic cannot
/// be that type; the generic form below derives from this so members close it.
/// </remarks>
public abstract class PolicyEndpointBase : EndpointTypeOptionBase
{
    /// <summary>Initializes a new instance of the <see cref="PolicyEndpointBase"/> class.</summary>
    /// <param name="name">The option's name.</param>
    /// <param name="endpointType">The endpoint class this option declares.</param>
    /// <param name="description">What the endpoint does.</param>
    protected PolicyEndpointBase(string name, Type endpointType, string description)
        : base(name, endpointType, description, "PolicyEndpoint")
    {
    }
}

/// <summary>Base for a policy endpoint that takes its identity from the endpoint class.</summary>
/// <typeparam name="TEndpoint">The endpoint class.</typeparam>
public abstract class PolicyEndpointBase<TEndpoint> : PolicyEndpointBase
    where TEndpoint : class
{
    /// <summary>Initializes a new instance of the <see cref="PolicyEndpointBase{TEndpoint}"/> class.</summary>
    protected PolicyEndpointBase()
        : base(DeriveName(typeof(TEndpoint)), typeof(TEndpoint), $"The {DeriveName(typeof(TEndpoint))} endpoint.")
    {
    }
}
