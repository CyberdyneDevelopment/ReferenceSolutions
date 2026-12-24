using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The GetDataOptionLimits endpoint (FDW-6348).</summary>
[WebMcpTool("get_data_option_limits", "Get the field lengths of data option rules and values.", ReadOnly = true)]
[TypeOption(typeof(DataStoreContainerEndpoints), "GetDataOptionLimits")]
public class GetDataOptionLimitsOption : DataStoreContainerEndpointBase<GetDataOptionLimitsEndpoint>
{
}
