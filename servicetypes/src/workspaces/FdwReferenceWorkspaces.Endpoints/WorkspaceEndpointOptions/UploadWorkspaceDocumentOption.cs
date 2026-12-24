using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The UploadWorkspaceDocument endpoint.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(WorkspaceEndpoints), "UploadWorkspaceDocument")]
public class UploadWorkspaceDocumentOption : WorkspaceEndpointBase<UploadWorkspaceDocumentEndpoint>
{
}
