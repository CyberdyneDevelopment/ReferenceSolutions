using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Authentication.Abstractions.Security;
using Microsoft.Extensions.Logging;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Endpoints;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to list the workspaces that own a resource (FDW-9475).</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name; auto-discovery is off, so a base with no declared concrete
/// compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class ListWorkspaceResourceOwnersEndpoint : ListWorkspaceResourceOwnersEndpointBase
{
    /// <inheritdoc />
    public ListWorkspaceResourceOwnersEndpoint(
        ILogger<ListWorkspaceResourceOwnersEndpointBase> logger,
        IWorkspaceResourceOwners owners,
        IWorkspaceConfigurationProvider workspaces,
        IWorkspaceAccessPolicy access,
        IAuthenticationContextAccessor authContext)
        : base(logger, owners, workspaces, access, authContext)
    {
    }
}
