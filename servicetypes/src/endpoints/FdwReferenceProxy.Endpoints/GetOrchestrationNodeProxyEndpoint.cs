using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays one orchestration node to the ETL server.</summary>
public sealed class GetOrchestrationNodeProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="GetOrchestrationNodeProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public GetOrchestrationNodeProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<GetOrchestrationNodeProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/nodes/{id}", "projects:read", "nodes/{id}",
            "Get an orchestration node (proxy)",
            "Forwards to the ETL server, which returns a single orchestration node by ID, with no children loaded.",
            "EtlOrchestrationNodes"))
    {
    }
}
