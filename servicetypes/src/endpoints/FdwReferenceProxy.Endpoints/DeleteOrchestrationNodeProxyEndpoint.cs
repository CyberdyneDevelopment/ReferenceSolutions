using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the delete of an orchestration node to the ETL server.</summary>
public sealed class DeleteOrchestrationNodeProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="DeleteOrchestrationNodeProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public DeleteOrchestrationNodeProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<DeleteOrchestrationNodeProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.DELETE, "/etl/nodes/{id}", "projects:write", "nodes/{id}",
            "Delete an orchestration node (proxy)",
            "Forwards to the ETL server, which soft-deletes the orchestration node.",
            "EtlOrchestrationNodes"))
    {
    }
}
