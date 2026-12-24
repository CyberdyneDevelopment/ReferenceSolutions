using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The UpdateGraphDataSet endpoint (FDW-5287).</summary>
[WebMcpTool("update_graph_data_set", "Update a Graph data set; what is left out is kept.")]
[TypeOption(typeof(DataSetEndpoints), "UpdateGraphDataSet")]
public class UpdateGraphDataSetOption : DataSetEndpointBase<UpdateGraphDataSetEndpoint>
{
}
