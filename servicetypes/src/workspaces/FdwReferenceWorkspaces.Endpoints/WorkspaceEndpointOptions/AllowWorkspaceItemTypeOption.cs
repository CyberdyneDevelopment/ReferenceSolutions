using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The AllowWorkspaceItemType endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("allow_workspace_item_type", "Let a workspace hold a type of item.")]
[TypeOption(typeof(WorkspaceEndpoints), "AllowWorkspaceItemType")]
public class AllowWorkspaceItemTypeOption : WorkspaceEndpointBase<AllowWorkspaceItemTypeEndpoint>
{
}
