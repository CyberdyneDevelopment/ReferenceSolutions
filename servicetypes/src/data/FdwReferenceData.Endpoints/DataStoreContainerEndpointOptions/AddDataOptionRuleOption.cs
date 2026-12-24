using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The AddDataOptionRule endpoint (FDW-6348).</summary>
[WebMcpTool("add_data_option_rule", "Add a data option rule with its values to a container.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "AddDataOptionRule")]
public class AddDataOptionRuleOption : DataStoreContainerEndpointBase<AddDataOptionRuleEndpoint>
{
}
