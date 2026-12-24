using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The AddGraphFieldNote endpoint (FDW-5452).</summary>
[WebMcpTool("add_graph_field_note", "Add a question or reply to a field of a Graph data set; the field's other notes are left as they are.")]
[TypeOption(typeof(DataSetEndpoints), "AddGraphFieldNote")]
public class AddGraphFieldNoteOption : DataSetEndpointBase<AddGraphFieldNoteEndpoint>
{
}
