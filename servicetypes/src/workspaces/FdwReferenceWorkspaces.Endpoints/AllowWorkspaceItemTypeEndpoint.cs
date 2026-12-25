using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Endpoints;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to let a workspace hold a type of item.</summary>
[ExcludeFromCodeCoverage]
public sealed class AllowWorkspaceItemTypeEndpoint : AllowWorkspaceItemTypeEndpointBase
{
    /// <inheritdoc />
    public AllowWorkspaceItemTypeEndpoint(
        IWorkspaceContents contents,
        ILogger<AllowWorkspaceItemTypeEndpointBase> logger)
        : base(contents, logger)
    {
    }
}
