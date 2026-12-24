using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The ChangeDataOptionRule endpoint (FDW-6348).</summary>
[WebMcpTool("change_data_option_rule", "Change a data option rule at the version it was read.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "ChangeDataOptionRule")]
public class ChangeDataOptionRuleOption : DataStoreContainerEndpointBase<ChangeDataOptionRuleEndpoint>
{
}
