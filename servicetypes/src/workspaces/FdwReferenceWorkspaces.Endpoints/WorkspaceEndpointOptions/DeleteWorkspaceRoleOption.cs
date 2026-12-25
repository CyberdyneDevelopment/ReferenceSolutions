using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The DeleteWorkspaceRole endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("delete_workspace_role", "Remove a role from a workspace.")]
[TypeOption(typeof(WorkspaceEndpoints), "DeleteWorkspaceRole")]
public class DeleteWorkspaceRoleOption : WorkspaceEndpointBase<DeleteWorkspaceRoleEndpoint>
{
}
