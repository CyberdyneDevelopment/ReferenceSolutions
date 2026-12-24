using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The GetDataOptionRule endpoint (FDW-6348).</summary>
[WebMcpTool("get_data_option_rule", "Get one data option rule with its values.", ReadOnly = true)]
[TypeOption(typeof(DataStoreContainerEndpoints), "GetDataOptionRule")]
public class GetDataOptionRuleOption : DataStoreContainerEndpointBase<GetDataOptionRuleEndpoint>
{
}
