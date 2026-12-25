using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The ListWorkspaceItemTypes endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_workspace_item_types", "List the types of item a workspace may hold.", ReadOnly = true)]
[TypeOption(typeof(WorkspaceEndpoints), "ListWorkspaceItemTypes")]
public class ListWorkspaceItemTypesOption : WorkspaceEndpointBase<ListWorkspaceItemTypesEndpoint>
{
}
