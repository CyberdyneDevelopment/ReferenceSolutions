using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The ValidateGraphDataSet endpoint (FDW-5287).</summary>
[WebMcpTool("validate_graph_data_set", "Check a Graph data set draft without saving it.", ReadOnly = true)]
[TypeOption(typeof(DataSetEndpoints), "ValidateGraphDataSet")]
public class ValidateGraphDataSetOption : DataSetEndpointBase<ValidateGraphDataSetEndpoint>
{
}
