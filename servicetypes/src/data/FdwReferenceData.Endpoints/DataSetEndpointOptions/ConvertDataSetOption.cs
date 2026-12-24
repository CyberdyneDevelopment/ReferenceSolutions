using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The ConvertDataSet endpoint (FDW-6972, FDW-6973).</summary>
[WebMcpTool("convert_data_set", "Convert a Simple, Compound or Federated data set to a Graph data set with the same name, fields and content.")]
[TypeOption(typeof(DataSetEndpoints), "ConvertDataSet")]
public class ConvertDataSetOption : DataSetEndpointBase<ConvertDataSetEndpoint>
{
}
