using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The ListDataOptionRuleHistory endpoint (FDW-6348).</summary>
[WebMcpTool("list_data_option_rule_history", "List the recorded changes of a container's data option rules.", ReadOnly = true)]
[TypeOption(typeof(DataStoreContainerEndpoints), "ListDataOptionRuleHistory")]
public class ListDataOptionRuleHistoryOption : DataStoreContainerEndpointBase<ListDataOptionRuleHistoryEndpoint>
{
}
