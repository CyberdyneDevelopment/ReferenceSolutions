namespace FdwReferenceMessaging.Endpoints.Tests;

/// <summary>
/// Serializes the test classes of this project that start FastEndpoints. <c>UseFastEndpoints</c> replaces the serializer options FastEndpoints keeps in a static (
/// <c>Config.SerOpts.Options</c>), then configures whichever instance the static holds when it reads it again; a class that starts a host while another has served a request through the
/// static finds an instance that is read-only, and the call throws "This JsonSerializerOptions instance is read-only or has already been used" (FDW-7399, round r258). The endpoint
/// options and the service resolver are static as well. Classes in one collection run one after another, so only one host of the project starts at a time; every other class of the
/// project still runs in parallel with them.
/// </summary>
[CollectionDefinition(nameof(FastEndpointsHostCollection))]
public sealed class FastEndpointsHostCollection
{
}
