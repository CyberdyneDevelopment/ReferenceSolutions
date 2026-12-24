using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The RemoveDataOptionRule endpoint (FDW-6348).</summary>
[WebMcpTool("remove_data_option_rule", "Remove a data option rule, keeping it so it can be restored.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "RemoveDataOptionRule")]
public class RemoveDataOptionRuleOption : DataStoreContainerEndpointBase<RemoveDataOptionRuleEndpoint>
{
}
