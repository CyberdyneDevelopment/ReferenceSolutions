using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceDataSets.Endpoints.DataSetEndpointOptions;

/// <summary>The AnswerGraphFieldNote endpoint (FDW-5452).</summary>
[WebMcpTool("answer_graph_field_note", "Mark a note on a field of a Graph data set answered; records who answered and when.")]
[TypeOption(typeof(DataSetEndpoints), "AnswerGraphFieldNote")]
public class AnswerGraphFieldNoteOption : DataSetEndpointBase<AnswerGraphFieldNoteEndpoint>
{
}
