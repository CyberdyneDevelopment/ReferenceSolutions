using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The AddDataOptionValues endpoint (FDW-6348).</summary>
[WebMcpTool("add_data_option_values", "Add values to a data option rule, all or none.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "AddDataOptionValues")]
public class AddDataOptionValuesOption : DataStoreContainerEndpointBase<AddDataOptionValuesEndpoint>
{
}
