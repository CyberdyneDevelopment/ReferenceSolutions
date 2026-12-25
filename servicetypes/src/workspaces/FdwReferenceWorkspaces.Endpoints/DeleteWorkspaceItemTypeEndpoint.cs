using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Endpoints;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to take a type of item off what a workspace may hold.</summary>
[ExcludeFromCodeCoverage]
public sealed class DeleteWorkspaceItemTypeEndpoint : DeleteWorkspaceItemTypeEndpointBase
{
    /// <inheritdoc />
    public DeleteWorkspaceItemTypeEndpoint(
        IWorkspaceContents contents,
        ILogger<DeleteWorkspaceItemTypeEndpointBase> logger)
        : base(contents, logger)
    {
    }
}
