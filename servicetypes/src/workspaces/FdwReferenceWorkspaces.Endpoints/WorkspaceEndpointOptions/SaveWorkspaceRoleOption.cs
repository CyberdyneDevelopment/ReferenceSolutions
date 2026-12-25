using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The SaveWorkspaceRole endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("save_workspace_role", "Add a role to a workspace, or change one it has.")]
[TypeOption(typeof(WorkspaceEndpoints), "SaveWorkspaceRole")]
public class SaveWorkspaceRoleOption : WorkspaceEndpointBase<SaveWorkspaceRoleEndpoint>
{
}
