using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStorePathEndpointOptions;

/// <summary>The AssignDataStoreContainerOwner endpoint (FDW-6967).</summary>
[WebMcpTool("assign_data_store_container_owner", "Make a workspace the owner of a container of a data store.")]
[TypeOption(typeof(DataStorePathEndpoints), "AssignDataStoreContainerOwner")]
public class AssignDataStoreContainerOwnerOption : DataStorePathEndpointBase<AssignDataStoreContainerOwnerEndpoint>
{
}
