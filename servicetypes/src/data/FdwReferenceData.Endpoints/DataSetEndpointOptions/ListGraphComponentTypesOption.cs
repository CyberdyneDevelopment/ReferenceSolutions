using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The ListGraphComponentTypes endpoint (FDW-5295).</summary>
[WebMcpTool("list_graph_component_types", "List the component types a Graph data set's graph allows.", ReadOnly = true)]
[TypeOption(typeof(DataSetEndpoints), "ListGraphComponentTypes")]
public class ListGraphComponentTypesOption : DataSetEndpointBase<ListGraphComponentTypesEndpoint>
{
}
