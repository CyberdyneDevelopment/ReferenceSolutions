using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStorePathEndpointOptions;

/// <summary>The ReleaseDataStoreContainerOwner endpoint (FDW-6967).</summary>
[WebMcpTool("release_data_store_container_owner", "Give a container of a data store back to the store.")]
[TypeOption(typeof(DataStorePathEndpoints), "ReleaseDataStoreContainerOwner")]
public class ReleaseDataStoreContainerOwnerOption : DataStorePathEndpointBase<ReleaseDataStoreContainerOwnerEndpoint>
{
}
