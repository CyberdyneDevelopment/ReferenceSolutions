using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The ListGraphRefusedComponentTypes endpoint (FDW-5455).</summary>
[WebMcpTool("list_graph_refused_component_types", "List the component types a Graph data set's graph refuses, with family and code.", ReadOnly = true)]
[TypeOption(typeof(DataSetEndpoints), "ListGraphRefusedComponentTypes")]
public class ListGraphRefusedComponentTypesOption : DataSetEndpointBase<ListGraphRefusedComponentTypesEndpoint>
{
}
