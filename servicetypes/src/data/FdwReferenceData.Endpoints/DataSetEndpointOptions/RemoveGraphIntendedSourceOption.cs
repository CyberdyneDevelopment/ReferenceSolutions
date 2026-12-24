using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The RemoveGraphIntendedSource endpoint (FDW-5452).</summary>
[WebMcpTool("remove_graph_intended_source", "Remove one intended source from a Graph data set.")]
[TypeOption(typeof(DataSetEndpoints), "RemoveGraphIntendedSource")]
public class RemoveGraphIntendedSourceOption : DataSetEndpointBase<RemoveGraphIntendedSourceEndpoint>
{
}
