using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The GetGraphDataSetGraph endpoint (FDW-5295).</summary>
[WebMcpTool("get_graph_data_set_graph", "Read a Graph data set's fields out and its graph in the shape a graph pipeline states one.", ReadOnly = true)]
[TypeOption(typeof(DataSetEndpoints), "GetGraphDataSetGraph")]
public class GetGraphDataSetGraphOption : DataSetEndpointBase<GetGraphDataSetGraphEndpoint>
{
}
