using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Fdw.Services.Workspaces.Endpoints;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to list the types of item a workspace may hold.</summary>
[ExcludeFromCodeCoverage]
public sealed class ListWorkspaceItemTypesEndpoint : ListWorkspaceItemTypesEndpointBase
{
    /// <inheritdoc />
    public ListWorkspaceItemTypesEndpoint(
        ILogger<ListWorkspaceItemTypesEndpointBase> logger)
        : base(logger)
    {
    }
}
