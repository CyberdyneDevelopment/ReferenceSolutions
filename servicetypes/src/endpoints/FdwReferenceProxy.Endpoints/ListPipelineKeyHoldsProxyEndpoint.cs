using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the list of the held keys from the ETL server (FDW-8012).</summary>
public sealed class ListPipelineKeyHoldsProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListPipelineKeyHoldsProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public ListPipelineKeyHoldsProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<ListPipelineKeyHoldsProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/pipeline-keys/holds", "pipelines:read", "pipeline-keys/holds",
            "List the held keys (proxy)",
            "Forwards to the ETL server, which owns run claims. Answers the holds that stand in the caller's tenant, the oldest first, a page at a time (page, pageSize): the key, who placed the hold, when and why.",
            "EtlOrchestration"))
    {
    }
}
