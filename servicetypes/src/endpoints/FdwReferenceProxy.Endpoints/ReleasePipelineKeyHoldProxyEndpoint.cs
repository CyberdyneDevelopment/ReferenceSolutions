using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the release of the hold on a run claim key to the ETL server (FDW-7486).</summary>
public sealed class ReleasePipelineKeyHoldProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ReleasePipelineKeyHoldProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public ReleasePipelineKeyHoldProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<ReleasePipelineKeyHoldProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.DELETE, "/etl/pipeline-keys/hold", "pipelines:hold", "pipeline-keys/hold",
            "Release the hold on a key (proxy)",
            "Forwards to the ETL server, which owns run claims. Lets the waiting runs the hold was stopping start, in the order they asked. The query value key states the key, percent-encoded.",
            "EtlOrchestration"))
    {
    }
}
