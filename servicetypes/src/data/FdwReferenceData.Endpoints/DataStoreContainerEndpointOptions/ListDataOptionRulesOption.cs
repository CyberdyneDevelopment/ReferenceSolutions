using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The ListDataOptionRules endpoint (FDW-6348).</summary>
[WebMcpTool("list_data_option_rules", "List the data option rules of a container, current or removed.", ReadOnly = true)]
[TypeOption(typeof(DataStoreContainerEndpoints), "ListDataOptionRules")]
public class ListDataOptionRulesOption : DataStoreContainerEndpointBase<ListDataOptionRulesEndpoint>
{
}
