using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The ListDataOptionTypes endpoint (FDW-6319).</summary>
[WebMcpTool("list_data_option_types", "List the data option types and their options.", ReadOnly = true)]
[TypeOption(typeof(DataStoreContainerEndpoints), "ListDataOptionTypes")]
public class ListDataOptionTypesOption : DataStoreContainerEndpointBase<ListDataOptionTypesEndpoint>
{
}
