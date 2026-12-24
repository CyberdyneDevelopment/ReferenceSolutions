using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The GetDataOptionTree endpoint (FDW-6348).</summary>
[WebMcpTool("get_data_option_tree", "Get every data option family and level from the DataTools root down.", ReadOnly = true)]
[TypeOption(typeof(DataStoreContainerEndpoints), "GetDataOptionTree")]
public class GetDataOptionTreeOption : DataStoreContainerEndpointBase<GetDataOptionTreeEndpoint>
{
}
