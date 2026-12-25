using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Endpoints;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to add a role to a workspace or change one it has.</summary>
[ExcludeFromCodeCoverage]
public sealed class SaveWorkspaceRoleEndpoint : SaveWorkspaceRoleEndpointBase
{
    /// <inheritdoc />
    public SaveWorkspaceRoleEndpoint(
        IWorkspaceContents contents,
        ILogger<SaveWorkspaceRoleEndpointBase> logger)
        : base(contents, logger)
    {
    }
}
