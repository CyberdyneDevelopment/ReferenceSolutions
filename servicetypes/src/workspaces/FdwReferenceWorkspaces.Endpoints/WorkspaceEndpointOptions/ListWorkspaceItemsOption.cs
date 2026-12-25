using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The ListWorkspaceItems endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_workspace_items", "List a workspace's items of one type.", ReadOnly = true)]
[TypeOption(typeof(WorkspaceEndpoints), "ListWorkspaceItems")]
public class ListWorkspaceItemsOption : WorkspaceEndpointBase<ListWorkspaceItemsEndpoint>
{
}
