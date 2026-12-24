using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The CreateGraphDataSet endpoint (FDW-5287).</summary>
[WebMcpTool("create_graph_data_set", "Create a Graph data set: its fields out and a graph of row components.")]
[TypeOption(typeof(DataSetEndpoints), "CreateGraphDataSet")]
public class CreateGraphDataSetOption : DataSetEndpointBase<CreateGraphDataSetEndpoint>
{
}
