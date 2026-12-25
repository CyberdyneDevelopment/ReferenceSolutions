using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The PromoteWorkspaceItems endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("promote_workspace_items", "Promote finished data sets and data stores from a workspace that holds development work into one that accepts promotions, in one move.")]
[TypeOption(typeof(WorkspaceEndpoints), "PromoteWorkspaceItems")]
public class PromoteWorkspaceItemsOption : WorkspaceEndpointBase<PromoteWorkspaceItemsEndpoint>
{
}
