using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Etl.Execution.Claims;
using Fdw.Services.Pipelines.Endpoints;
using Fdw.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// List the held keys of the caller's tenant (FDW-8012). Inherits the route, the <c>pipelines:read</c> policy and the tenant and paging handling from the Tier 2 base.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListPipelineKeyHoldsEndpoint : ListPipelineKeyHoldsEndpointBase
{
    /// <inheritdoc />
    public ListPipelineKeyHoldsEndpoint(
        IPipelineKeyHolds holds,
        IAuthenticationContextAccessor authentication,
        IUserConfigurationProvider users,
        IAuthorizationService authorization,
        ILogger<ListPipelineKeyHoldsEndpoint> logger)
        : base(logger, holds, authentication, users, authorization)
    {
    }
}
