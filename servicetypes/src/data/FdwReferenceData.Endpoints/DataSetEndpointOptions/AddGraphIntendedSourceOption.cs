using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The AddGraphIntendedSource endpoint (FDW-5452).</summary>
[WebMcpTool("add_graph_intended_source", "Add a data store or data set an abstract Graph data set intends to read; the others are left as they are.")]
[TypeOption(typeof(DataSetEndpoints), "AddGraphIntendedSource")]
public class AddGraphIntendedSourceOption : DataSetEndpointBase<AddGraphIntendedSourceEndpoint>
{
}
