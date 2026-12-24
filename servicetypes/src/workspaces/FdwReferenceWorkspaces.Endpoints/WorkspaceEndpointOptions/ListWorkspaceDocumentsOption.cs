using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The ListWorkspaceDocuments endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_workspace_documents", "List the documents added to a data project, optionally those about one subject.", ReadOnly = true)]
[TypeOption(typeof(WorkspaceEndpoints), "ListWorkspaceDocuments")]
public class ListWorkspaceDocumentsOption : WorkspaceEndpointBase<ListWorkspaceDocumentsEndpoint>
{
}
