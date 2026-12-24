using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the removal of an offer of a pipeline to the ETL server (FDW-7486).</summary>
public sealed class RemovePipelineOfferProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="RemovePipelineOfferProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public RemovePipelineOfferProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<RemovePipelineOfferProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.DELETE, "/etl/pipelines/{PipelineId}/offers/{OfferId}", "pipelines:offer", "pipelines/{PipelineId}/offers/{OfferId}",
            "Remove an offer of a pipeline (proxy)",
            "Forwards to the ETL server, which owns pipeline offers. Removes one offer.",
            "EtlOrchestration"))
    {
    }
}
