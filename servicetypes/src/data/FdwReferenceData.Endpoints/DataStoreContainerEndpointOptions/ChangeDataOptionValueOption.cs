using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The ChangeDataOptionValue endpoint (FDW-6348).</summary>
[WebMcpTool("change_data_option_value", "Change one value of a data option rule.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "ChangeDataOptionValue")]
public class ChangeDataOptionValueOption : DataStoreContainerEndpointBase<ChangeDataOptionValueEndpoint>
{
}
