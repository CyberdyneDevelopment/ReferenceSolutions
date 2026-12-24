using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the creation of an orchestration node to the ETL server.</summary>
public sealed class CreateOrchestrationNodeProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="CreateOrchestrationNodeProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public CreateOrchestrationNodeProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<CreateOrchestrationNodeProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.POST, "/etl/nodes", "projects:write", "nodes",
            "Create an orchestration node (proxy)",
            "Forwards to the ETL server, which creates an orchestration node of any type.",
            "EtlOrchestrationNodes"))
    {
    }
}
