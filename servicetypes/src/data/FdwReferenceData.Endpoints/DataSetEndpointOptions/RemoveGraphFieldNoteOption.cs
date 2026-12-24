using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The RemoveGraphFieldNote endpoint (FDW-5452).</summary>
[WebMcpTool("remove_graph_field_note", "Remove one note from a field of a Graph data set.")]
[TypeOption(typeof(DataSetEndpoints), "RemoveGraphFieldNote")]
public class RemoveGraphFieldNoteOption : DataSetEndpointBase<RemoveGraphFieldNoteEndpoint>
{
}
