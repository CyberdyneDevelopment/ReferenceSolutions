using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the hold on a run claim key to the ETL server (FDW-7486).</summary>
public sealed class PlacePipelineKeyHoldProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="PlacePipelineKeyHoldProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public PlacePipelineKeyHoldProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<PlacePipelineKeyHoldProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.POST, "/etl/pipeline-keys/hold", "pipelines:hold", "pipeline-keys/hold",
            "Hold a key (proxy)",
            "Forwards to the ETL server, which owns run claims. Stops the waiting runs on a key from starting until the hold is released. The hold is the signed-in person's, in their tenant, and states why.",
            "EtlOrchestration"))
    {
    }
}
