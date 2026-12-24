using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The ListWorkspaceResources endpoint (FDW-9475).</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_workspace_resources", "List what a data project holds: each resource's kind, id, label and relationship, narrowed by relationship and kind.", ReadOnly = true)]
[TypeOption(typeof(WorkspaceEndpoints), "ListWorkspaceResources")]
public class ListWorkspaceResourcesOption : WorkspaceEndpointBase<ListWorkspaceResourcesEndpoint>
{
}
