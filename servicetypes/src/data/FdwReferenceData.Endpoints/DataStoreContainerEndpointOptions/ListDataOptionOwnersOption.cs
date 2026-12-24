using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The ListDataOptionOwners endpoint (FDW-6348).</summary>
[WebMcpTool("list_data_option_owners", "List the organizations or workspaces the caller may own a data option rule in.", ReadOnly = true)]
[TypeOption(typeof(DataStoreContainerEndpoints), "ListDataOptionOwners")]
public class ListDataOptionOwnersOption : DataStoreContainerEndpointBase<ListDataOptionOwnersEndpoint>
{
}
