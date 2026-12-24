using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The ListDataOptionRows endpoint (FDW-6319).</summary>
[WebMcpTool("list_data_option_rows", "List the option rows of a data store container.", ReadOnly = true)]
[TypeOption(typeof(DataStoreContainerEndpoints), "ListDataOptionRows")]
public class ListDataOptionRowsOption : DataStoreContainerEndpointBase<ListDataOptionRowsEndpoint>
{
}
