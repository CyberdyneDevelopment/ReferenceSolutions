using System;
using FastEndpoints;
using Microsoft.AspNetCore.Builder;

namespace FdwReference.Tests;

/// <summary>
/// Starts FastEndpoints in a test host with every member of its endpoint options that any RST test host sets (FDW-9844).
/// </summary>
/// <remarks>
/// <para>
/// FastEndpoints keeps its configuration (<c>Config.Endpoints</c> and the rest) in process-wide statics, and <c>UseFastEndpoints(c =&gt; ...)</c> changes only the members its
/// action sets: every other member stays as the previous host in the process left it. A test process starts many hosts, one after another, in an order xunit chooses
/// for each run. So a host that sets only the route prefix runs with the endpoint checks of the host before it, and a host that sets only the checks runs under the
/// route prefix of the host before it. In FdwReferenceEtl.Endpoints.Tests that gave three answers for one commit: all passed, the node tests were refused with 403
/// AUTHTARGET-101007 (they ran after a scenario rig that attached RST's endpoint checks), or the target scenarios got 404 (they ran after a node test that set
/// "api/v1"). <c>FastEndpointsHostCollection</c> (FDW-7399) makes the hosts run one at a time; it does not reset what a host leaves behind.
/// </para>
/// <para>
/// So every test host starts FastEndpoints through <see cref="Serve"/>, which sets each member a test host sets, from the arguments: nothing a host leaves out can be
/// inherited. Both parameters have no default; a host states null for "none". A member a later host sets is added here as a parameter, which makes every host state it.
/// FdwReferenceEndpointOptions.Tests refuses a <c>UseFastEndpoints</c> call in the tests outside this file. Compiled into every test project that references
/// FastEndpoints (see <c>tests/Directory.Build.props</c>).
/// </para>
/// </remarks>
internal static class FastEndpointsTestHost
{
    /// <summary>Adds FastEndpoints to the host's pipeline with the route prefix and the endpoint configurator the host states.</summary>
    /// <param name="app">The host.</param>
    /// <param name="routePrefix">The prefix every route of the host is served under, or null for none.</param>
    /// <param name="configurator">What is applied to each endpoint's definition (as RST's <c>Endpoints.AttachEndpointChecks</c>), or null for nothing.</param>
    /// <returns>The host.</returns>
    internal static IApplicationBuilder Serve(IApplicationBuilder app, string? routePrefix, Action<EndpointDefinition>? configurator)
        => app.UseFastEndpoints(config =>
        {
            config.Endpoints.RoutePrefix = routePrefix;
            config.Endpoints.Configurator = configurator;
        });
}
