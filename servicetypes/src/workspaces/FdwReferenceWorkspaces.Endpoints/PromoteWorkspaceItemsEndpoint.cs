using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Workspaces.Endpoints;
using Fdw.Services.Workspaces.Promotions;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to promote items from a workspace into another.</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name — auto-discovery is off, so a base with no declared concrete
/// compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class PromoteWorkspaceItemsEndpoint : PromoteWorkspaceItemsEndpointBase
{
    /// <inheritdoc />
    public PromoteWorkspaceItemsEndpoint(IWorkspacePromotion promotion)
        : base(promotion)
    {
    }
}
