using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The PreviewGraphDataSet endpoint (FDW-5454).</summary>
[WebMcpTool("preview_graph_data_set", "Preview the rows of a Graph data set draft without saving it.", ReadOnly = true)]
[TypeOption(typeof(DataSetEndpoints), "PreviewGraphDataSet")]
public class PreviewGraphDataSetOption : DataSetEndpointBase<PreviewGraphDataSetEndpoint>
{
}
