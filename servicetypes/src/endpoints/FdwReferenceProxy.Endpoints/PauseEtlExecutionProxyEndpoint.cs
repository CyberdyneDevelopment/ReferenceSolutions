using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the pause of an execution to the ETL server.</summary>
public sealed class PauseEtlExecutionProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="PauseEtlExecutionProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public PauseEtlExecutionProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<PauseEtlExecutionProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.POST, "/etl/executions/{id}/pause", "pipelines:execute", "executions/{id}/pause",
            "Pause a running execution (proxy)",
            "Forwards to the ETL server, which owns executions. Only an execution in the Running state can be paused.",
            "EtlOrchestration"))
    {
    }
}
