using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The ListDataOptionCustodians endpoint (FDW-6348).</summary>
[WebMcpTool("list_data_option_custodians", "List the people who may be a data option rule's custodian.", ReadOnly = true)]
[TypeOption(typeof(DataStoreContainerEndpoints), "ListDataOptionCustodians")]
public class ListDataOptionCustodiansOption : DataStoreContainerEndpointBase<ListDataOptionCustodiansEndpoint>
{
}
