using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The ListDataOptionPermissions endpoint (FDW-6348).</summary>
[WebMcpTool("list_data_option_permissions", "List the permissions a data option rule may require of the caller.", ReadOnly = true)]
[TypeOption(typeof(DataStoreContainerEndpoints), "ListDataOptionPermissions")]
public class ListDataOptionPermissionsOption : DataStoreContainerEndpointBase<ListDataOptionPermissionsEndpoint>
{
}
