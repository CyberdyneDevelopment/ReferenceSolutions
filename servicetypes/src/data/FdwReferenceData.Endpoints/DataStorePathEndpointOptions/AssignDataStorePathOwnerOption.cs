using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStorePathEndpointOptions;

/// <summary>The AssignDataStorePathOwner endpoint (FDW-6967).</summary>
[WebMcpTool("assign_data_store_path_owner", "Make a workspace the owner of a path of a data store.")]
[TypeOption(typeof(DataStorePathEndpoints), "AssignDataStorePathOwner")]
public class AssignDataStorePathOwnerOption : DataStorePathEndpointBase<AssignDataStorePathOwnerEndpoint>
{
}
