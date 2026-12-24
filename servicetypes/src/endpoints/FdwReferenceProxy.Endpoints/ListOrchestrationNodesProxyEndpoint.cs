using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the list of root orchestration nodes to the ETL server.</summary>
public sealed class ListOrchestrationNodesProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListOrchestrationNodesProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public ListOrchestrationNodesProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<ListOrchestrationNodesProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/nodes", "projects:read", "nodes",
            "List root orchestration nodes (proxy)",
            "Forwards to the ETL server, which returns every root-level orchestration node (no parent).",
            "EtlOrchestrationNodes"))
    {
    }
}
