using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>The GetWorkspaceDocumentContent endpoint.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(WorkspaceEndpoints), "GetWorkspaceDocumentContent")]
public class GetWorkspaceDocumentContentOption : WorkspaceEndpointBase<GetWorkspaceDocumentContentEndpoint>
{
}
