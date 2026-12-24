using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays a new offer of a pipeline to the ETL server (FDW-7486).</summary>
public sealed class AddPipelineOfferProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="AddPipelineOfferProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public AddPipelineOfferProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<AddPipelineOfferProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.POST, "/etl/pipelines/{PipelineId}/offers", "pipelines:offer", "pipelines/{PipelineId}/offers",
            "Offer a pipeline (proxy)",
            "Forwards to the ETL server, which owns pipeline offers. Offers the pipeline to the whole tenant (no person and no role), to one person or to the holders of one role; not to a person and a role at once.",
            "EtlOrchestration"))
    {
    }
}
