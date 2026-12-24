using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The CheckDataOptionPath endpoint (FDW-6348).</summary>
[WebMcpTool("check_data_option_path", "Check that a data option path resolves at every level and ends at a leaf.", ReadOnly = true)]
[TypeOption(typeof(DataStoreContainerEndpoints), "CheckDataOptionPath")]
public class CheckDataOptionPathOption : DataStoreContainerEndpointBase<CheckDataOptionPathEndpoint>
{
}
