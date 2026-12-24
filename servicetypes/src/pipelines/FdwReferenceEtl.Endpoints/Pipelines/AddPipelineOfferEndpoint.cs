using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Pipelines.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// Offer a pipeline to the tenant, a person or a role (FDW-6135). Inherits the route, the <c>pipelines:offer</c> policy and the tenant handling from the Tier 2 base.
/// </summary>
[ExcludeFromCodeCoverage]
public class AddPipelineOfferEndpoint : AddPipelineOfferEndpointBase
{
    /// <inheritdoc />
    public AddPipelineOfferEndpoint(IPipelineOfferService offers, ILogger<AddPipelineOfferEndpoint> logger)
        : base(logger, offers)
    {
    }
}
