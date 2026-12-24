using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Pipelines.Endpoints;
using Fdw.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// List the offers of a pipeline: the tenant, persons and roles it is offered to (FDW-6135). Inherits the route, the <c>pipelines:offer</c> policy and the tenant handling from the Tier 2 base.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListPipelineOffersEndpoint : ListPipelineOffersEndpointBase
{
    /// <inheritdoc />
    public ListPipelineOffersEndpoint(IPipelineOfferService offers, IUserConfigurationProvider users, IAuthorizationService authorization, ILogger<ListPipelineOffersEndpoint> logger)
        : base(logger, offers, users, authorization)
    {
    }
}
