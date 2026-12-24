using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the update of an orchestration node to the ETL server.</summary>
public sealed class UpdateOrchestrationNodeProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="UpdateOrchestrationNodeProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public UpdateOrchestrationNodeProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<UpdateOrchestrationNodeProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.PATCH, "/etl/nodes/{id}", "projects:write", "nodes/{id}",
            "Update an orchestration node (proxy)",
            "Forwards to the ETL server, which updates fields on an existing orchestration node.",
            "EtlOrchestrationNodes"))
    {
    }
}
