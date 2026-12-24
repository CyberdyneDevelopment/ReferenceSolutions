using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The AnswerWorkspaceNote endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("answer_workspace_note", "Mark a question in a data project answered, or open it again.")]
[TypeOption(typeof(WorkspaceEndpoints), "AnswerWorkspaceNote")]
public class AnswerWorkspaceNoteOption : WorkspaceEndpointBase<AnswerWorkspaceNoteEndpoint>
{
}
