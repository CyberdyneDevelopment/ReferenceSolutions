using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Endpoints;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to remove a workspace template.</summary>
[ExcludeFromCodeCoverage]
public sealed class DeleteWorkspaceTemplateEndpoint : DeleteWorkspaceTemplateEndpointBase
{
    /// <inheritdoc />
    public DeleteWorkspaceTemplateEndpoint(
        IWorkspaceTemplates templates,
        IAuthenticationContextAccessor authentication,
        ILogger<DeleteWorkspaceTemplateEndpointBase> logger)
        : base(templates, authentication, logger)
    {
    }
}
