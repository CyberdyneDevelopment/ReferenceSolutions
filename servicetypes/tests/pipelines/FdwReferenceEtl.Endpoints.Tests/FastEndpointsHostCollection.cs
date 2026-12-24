namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// Serializes the test classes of this project that start FastEndpoints. <c>UseFastEndpoints</c> replaces the serializer options FastEndpoints keeps in a static (
/// <c>Config.SerOpts.Options</c>), then configures whichever instance the static holds when it reads it again; a class that starts a host while another has served a request through the
/// static finds an instance that is read-only, and the call throws "This JsonSerializerOptions instance is read-only or has already been used" (FDW-7399, round r258). The endpoint
/// options and the service resolver are static as well. Classes in one collection run one after another, so only one host of the project starts at a time.
/// Running one at a time does not reset what a host leaves in the statics: a host that sets only the route prefix would run with the endpoint checks the host before it attached,
/// and the reverse (FDW-9844: the node tests were refused with 403 AUTHTARGET-101007 after the target scenarios ran, and the scenarios got 404 after a node test ran). So every host
/// starts FastEndpoints through <c>FastEndpointsTestHost.Serve</c>, which sets each endpoint option a test host sets.
/// </summary>
[CollectionDefinition(nameof(FastEndpointsHostCollection))]
public sealed class FastEndpointsHostCollection
{
}
