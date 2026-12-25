using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The DeleteWorkspaceItemType endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("delete_workspace_item_type", "Take a type of item off what a workspace may hold.")]
[TypeOption(typeof(WorkspaceEndpoints), "DeleteWorkspaceItemType")]
public class DeleteWorkspaceItemTypeOption : WorkspaceEndpointBase<DeleteWorkspaceItemTypeEndpoint>
{
}
