using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the status of every pipeline to the ETL server.</summary>
public sealed class BulkPipelineStatusProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="BulkPipelineStatusProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public BulkPipelineStatusProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<BulkPipelineStatusProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/pipelines/status", "pipelines:read", "etl/pipelines/status",
            "Get the status of every pipeline (proxy)",
            "Forwards to the ETL server, which returns the current status of all configured pipelines in one call.",
            "EtlOrchestration"))
    {
    }
}
