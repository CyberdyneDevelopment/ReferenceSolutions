using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Endpoints;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to list a workspace's items of one type.</summary>
[ExcludeFromCodeCoverage]
public sealed class ListWorkspaceItemsEndpoint : ListWorkspaceItemsEndpointBase
{
    /// <inheritdoc />
    public ListWorkspaceItemsEndpoint(
        ILogger<ListWorkspaceItemsEndpointBase> logger,
        IWorkspaceItems items)
        : base(logger, items)
    {
    }
}
