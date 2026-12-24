using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The ClearDataStoreContainerPaging endpoint.</summary>
[WebMcpTool("clear_data_store_container_paging", "Return a data store container to its connection's paging.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "ClearDataStoreContainerPaging")]
public class ClearDataStoreContainerPagingOption : DataStoreContainerEndpointBase<ClearDataStoreContainerPagingEndpoint>
{
}
