using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The RestoreDataOptionRule endpoint (FDW-6348).</summary>
[WebMcpTool("restore_data_option_rule", "Restore a removed data option rule, switched off.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "RestoreDataOptionRule")]
public class RestoreDataOptionRuleOption : DataStoreContainerEndpointBase<RestoreDataOptionRuleEndpoint>
{
}
