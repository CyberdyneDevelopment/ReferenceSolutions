using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The DescribeGraphDataSet endpoint (FDW-5504).</summary>
[WebMcpTool("describe_graph_data_set", "Describe the fields at every node of a Graph data set draft without saving it.", ReadOnly = true)]
[TypeOption(typeof(DataSetEndpoints), "DescribeGraphDataSet")]
public class DescribeGraphDataSetOption : DataSetEndpointBase<DescribeGraphDataSetEndpoint>
{
}
