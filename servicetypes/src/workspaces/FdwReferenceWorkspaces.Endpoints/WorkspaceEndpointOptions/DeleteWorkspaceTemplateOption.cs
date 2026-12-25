using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The DeleteWorkspaceTemplate endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("delete_workspace_template", "Remove a workspace template.")]
[TypeOption(typeof(WorkspaceEndpoints), "DeleteWorkspaceTemplate")]
public class DeleteWorkspaceTemplateOption : WorkspaceEndpointBase<DeleteWorkspaceTemplateEndpoint>
{
}
