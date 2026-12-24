using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The SetDataStoreContainerPaging endpoint.</summary>
[WebMcpTool("set_data_store_container_paging", "Set the paging a data store container states for itself.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "SetDataStoreContainerPaging")]
public class SetDataStoreContainerPagingOption : DataStoreContainerEndpointBase<SetDataStoreContainerPagingEndpoint>
{
}
