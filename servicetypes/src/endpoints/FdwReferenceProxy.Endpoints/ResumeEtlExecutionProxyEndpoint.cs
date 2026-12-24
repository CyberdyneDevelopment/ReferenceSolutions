using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the resume of an execution to the ETL server.</summary>
public sealed class ResumeEtlExecutionProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ResumeEtlExecutionProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public ResumeEtlExecutionProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<ResumeEtlExecutionProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.POST, "/etl/executions/{id}/resume", "pipelines:execute", "executions/{id}/resume",
            "Resume a paused execution (proxy)",
            "Forwards to the ETL server, which owns executions. Only an execution in the Paused state can be resumed.",
            "EtlOrchestration"))
    {
    }
}
