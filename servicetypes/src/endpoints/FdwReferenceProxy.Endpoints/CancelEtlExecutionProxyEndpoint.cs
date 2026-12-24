using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the cancel of an execution to the ETL server.</summary>
public sealed class CancelEtlExecutionProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="CancelEtlExecutionProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public CancelEtlExecutionProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<CancelEtlExecutionProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.POST, "/etl/executions/{id}/cancel", "pipelines:execute", "executions/{id}/cancel",
            "Cancel a running or paused execution (proxy)",
            "Forwards to the ETL server, which owns executions. A completed or failed execution cannot be cancelled.",
            "EtlOrchestration"))
    {
    }
}
