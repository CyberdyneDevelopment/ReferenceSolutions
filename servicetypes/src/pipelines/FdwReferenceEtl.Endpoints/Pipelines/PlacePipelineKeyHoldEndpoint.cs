using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Etl.Execution.Claims;
using Fdw.Services.Pipelines.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// Place a hold on a key (stops its waiting runs) (FDW-6939). Inherits the route, the <c>pipelines:hold</c> policy and the caller and tenant handling from the Tier 2 base.
/// </summary>
[ExcludeFromCodeCoverage]
public class PlacePipelineKeyHoldEndpoint : PlacePipelineKeyHoldEndpointBase
{
    /// <inheritdoc />
    public PlacePipelineKeyHoldEndpoint(
        IPipelineKeyHolds holds,
        IAuthenticationContextAccessor authentication,
        ILogger<PlacePipelineKeyHoldEndpoint> logger)
        : base(logger, holds, authentication)
    {
    }
}
