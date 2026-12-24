using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The AddDataOptionRows endpoint (FDW-6319).</summary>
[WebMcpTool("add_data_option_rows", "Add option rows to a data store container, all or none.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "AddDataOptionRows")]
public class AddDataOptionRowsOption : DataStoreContainerEndpointBase<AddDataOptionRowsEndpoint>
{
}
