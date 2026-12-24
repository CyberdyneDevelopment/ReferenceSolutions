using System;
using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEtlJobs.Endpoints.Triggers;

/// <summary>What a trigger starts a run with (FDW-9533): the caller, the services of the request, and the logger of the route that was called.</summary>
[ExcludeFromCodeCoverage]
public sealed class ItemTriggerContext
{
    /// <summary>Initializes a new instance of the <see cref="ItemTriggerContext"/> class.</summary>
    /// <param name="caller">The principal of the call; one with no tenant makes the run act in the tenant the request relays.</param>
    /// <param name="services">The services of the request, from which a trigger takes the ones it starts a run with.</param>
    /// <param name="logger">The logger of the route that was called.</param>
    public ItemTriggerContext(ClaimsPrincipal caller, IServiceProvider services, ILogger logger)
    {
        Caller = caller;
        Services = services;
        Logger = logger;
    }

    /// <summary>Gets the principal of the call.</summary>
    public ClaimsPrincipal Caller { get; }

    /// <summary>Gets the services of the request.</summary>
    public IServiceProvider Services { get; }

    /// <summary>Gets the logger of the route that was called.</summary>
    public ILogger Logger { get; }
}
