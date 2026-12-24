using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The ListWorkspaceResourceOwners endpoint (FDW-9475).</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_workspace_resource_owners", "List the data projects that own a resource, by its kind and id; one the caller may not see is left out.", ReadOnly = true)]
[TypeOption(typeof(WorkspaceEndpoints), "ListWorkspaceResourceOwners")]
public class ListWorkspaceResourceOwnersOption : WorkspaceEndpointBase<ListWorkspaceResourceOwnersEndpoint>
{
}
