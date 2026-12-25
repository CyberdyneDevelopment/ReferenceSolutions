using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Endpoints;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to add a workspace template or change one.</summary>
[ExcludeFromCodeCoverage]
public sealed class SaveWorkspaceTemplateEndpoint : SaveWorkspaceTemplateEndpointBase
{
    /// <inheritdoc />
    public SaveWorkspaceTemplateEndpoint(
        IWorkspaceTemplates templates,
        IAuthenticationContextAccessor authentication,
        ILogger<SaveWorkspaceTemplateEndpointBase> logger)
        : base(templates, authentication, logger)
    {
    }
}
