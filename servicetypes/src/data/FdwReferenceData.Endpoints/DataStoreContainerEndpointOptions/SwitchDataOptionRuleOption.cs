using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The SwitchDataOptionRule endpoint (FDW-6348).</summary>
[WebMcpTool("switch_data_option_rule", "Switch a data option rule on or off.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "SwitchDataOptionRule")]
public class SwitchDataOptionRuleOption : DataStoreContainerEndpointBase<SwitchDataOptionRuleEndpoint>
{
}
