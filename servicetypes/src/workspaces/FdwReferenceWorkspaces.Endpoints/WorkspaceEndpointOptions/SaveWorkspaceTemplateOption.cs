using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The SaveWorkspaceTemplate endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("save_workspace_template", "Add a workspace template, or change one.")]
[TypeOption(typeof(WorkspaceEndpoints), "SaveWorkspaceTemplate")]
public class SaveWorkspaceTemplateOption : WorkspaceEndpointBase<SaveWorkspaceTemplateEndpoint>
{
}
