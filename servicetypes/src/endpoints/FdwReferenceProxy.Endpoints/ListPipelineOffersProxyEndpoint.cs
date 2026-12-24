using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the list of a pipeline's offers from the ETL server (FDW-7486).</summary>
public sealed class ListPipelineOffersProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListPipelineOffersProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public ListPipelineOffersProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<ListPipelineOffersProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/pipelines/{PipelineId}/offers", "pipelines:offer", "pipelines/{PipelineId}/offers",
            "List the offers of a pipeline (proxy)",
            "Forwards to the ETL server, which owns pipeline offers. Answers the offers that stand for the pipeline in the caller's tenant: the whole tenant, a person or a role.",
            "EtlOrchestration"))
    {
    }
}
