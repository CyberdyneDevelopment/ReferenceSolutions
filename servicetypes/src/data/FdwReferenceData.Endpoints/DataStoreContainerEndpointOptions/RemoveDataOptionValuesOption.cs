using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The RemoveDataOptionValues endpoint (FDW-6348).</summary>
[WebMcpTool("remove_data_option_values", "Remove values of a data option rule, keeping them.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "RemoveDataOptionValues")]
public class RemoveDataOptionValuesOption : DataStoreContainerEndpointBase<RemoveDataOptionValuesEndpoint>
{
}
