using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataStores.Endpoints.DataStoreContainerEndpointOptions;

/// <summary>The ListContainerFieldValues endpoint (FDW-6319).</summary>
[WebMcpTool("list_container_field_values", "Search the distinct values of a container column.", ReadOnly = true)]
[TypeOption(typeof(DataStoreContainerEndpoints), "ListContainerFieldValues")]
public class ListContainerFieldValuesOption : DataStoreContainerEndpointBase<ListContainerFieldValuesEndpoint>
{
}
