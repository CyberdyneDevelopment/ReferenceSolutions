namespace FdwReferenceDocumentRecords.Endpoints.Tests;

/// <summary>
/// Serializes the test classes of this project that start FastEndpoints. <c>UseFastEndpoints</c> replaces the serializer options FastEndpoints keeps in a static
/// (<c>Config.SerOpts.Options</c>), then configures whichever instance the static holds when it reads it again; a class that starts a host while another has served a
/// request through the static finds an instance that is read-only, and the call throws "This JsonSerializerOptions instance is read-only or has already been used".
/// Classes in one collection run one after another, so only one host of the project starts at a time.
/// </summary>
[CollectionDefinition(nameof(FastEndpointsHostCollection))]
public sealed class FastEndpointsHostCollection
{
}
