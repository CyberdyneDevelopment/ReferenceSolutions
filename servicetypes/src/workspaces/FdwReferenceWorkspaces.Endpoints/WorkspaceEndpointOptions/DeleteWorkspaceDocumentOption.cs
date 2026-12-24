using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The DeleteWorkspaceDocument endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("delete_workspace_document", "Delete a document of a data project: its file is removed and its record retired.")]
[TypeOption(typeof(WorkspaceEndpoints), "DeleteWorkspaceDocument")]
public class DeleteWorkspaceDocumentOption : WorkspaceEndpointBase<DeleteWorkspaceDocumentEndpoint>
{
}
