using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The ListWorkspaceTemplates endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_workspace_templates", "List the templates a workspace is made from.", ReadOnly = true)]
[TypeOption(typeof(WorkspaceEndpoints), "ListWorkspaceTemplates")]
public class ListWorkspaceTemplatesOption : WorkspaceEndpointBase<ListWorkspaceTemplatesEndpoint>
{
}
