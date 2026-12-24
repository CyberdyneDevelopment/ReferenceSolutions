using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Pipelines.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// Remove one offer of a pipeline (FDW-6135). Inherits the route, the <c>pipelines:offer</c> policy and the tenant handling from the Tier 2 base.
/// </summary>
[ExcludeFromCodeCoverage]
public class RemovePipelineOfferEndpoint : RemovePipelineOfferEndpointBase
{
    /// <inheritdoc />
    public RemovePipelineOfferEndpoint(IPipelineOfferService offers, ILogger<RemovePipelineOfferEndpoint> logger)
        : base(logger, offers)
    {
    }
}
