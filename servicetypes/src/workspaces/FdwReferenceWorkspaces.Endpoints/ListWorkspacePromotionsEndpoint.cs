using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Workspaces.Endpoints;
using Fdw.Services.Workspaces.Promotions;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to list what a workspace received by promotion and what it handed on.</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name — auto-discovery is off, so a base with no declared concrete
/// compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class ListWorkspacePromotionsEndpoint : ListWorkspacePromotionsEndpointBase
{
    /// <inheritdoc />
    public ListWorkspacePromotionsEndpoint(IWorkspacePromotion promotion)
        : base(promotion)
    {
    }
}
