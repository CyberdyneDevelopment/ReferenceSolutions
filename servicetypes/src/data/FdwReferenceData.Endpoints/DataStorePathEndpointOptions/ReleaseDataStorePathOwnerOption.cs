using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStorePathEndpointOptions;

/// <summary>The ReleaseDataStorePathOwner endpoint (FDW-6967).</summary>
[WebMcpTool("release_data_store_path_owner", "Give a path of a data store back to the store.")]
[TypeOption(typeof(DataStorePathEndpoints), "ReleaseDataStorePathOwner")]
public class ReleaseDataStorePathOwnerOption : DataStorePathEndpointBase<ReleaseDataStorePathOwnerEndpoint>
{
}
