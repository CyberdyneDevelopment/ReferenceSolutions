using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The ListWorkspacePromotions endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_workspace_promotions", "List the items promoted into a workspace and out of it, newest first.", ReadOnly = true)]
[TypeOption(typeof(WorkspaceEndpoints), "ListWorkspacePromotions")]
public class ListWorkspacePromotionsOption : WorkspaceEndpointBase<ListWorkspacePromotionsEndpoint>
{
}
