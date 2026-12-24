using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The RemoveDataOptionRows endpoint (FDW-6319).</summary>
[WebMcpTool("remove_data_option_rows", "Remove option rows of a data store container by id, all or none.")]
[TypeOption(typeof(DataStoreContainerEndpoints), "RemoveDataOptionRows")]
public class RemoveDataOptionRowsOption : DataStoreContainerEndpointBase<RemoveDataOptionRowsEndpoint>
{
}
