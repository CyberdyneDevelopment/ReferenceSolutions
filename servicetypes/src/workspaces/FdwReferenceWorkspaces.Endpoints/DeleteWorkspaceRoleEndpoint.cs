using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Endpoints;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to remove a role from a workspace.</summary>
[ExcludeFromCodeCoverage]
public sealed class DeleteWorkspaceRoleEndpoint : DeleteWorkspaceRoleEndpointBase
{
    /// <inheritdoc />
    public DeleteWorkspaceRoleEndpoint(
        IWorkspaceContents contents,
        ILogger<DeleteWorkspaceRoleEndpointBase> logger)
        : base(contents, logger)
    {
    }
}
