using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The ChangeDataOptionRow endpoint (FDW-6319).</summary>
[WebMcpTool("change_data_option_row", "Change one option row of a data store container.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "ChangeDataOptionRow")]
public class ChangeDataOptionRowOption : DataStoreContainerEndpointBase<ChangeDataOptionRowEndpoint>
{
}
