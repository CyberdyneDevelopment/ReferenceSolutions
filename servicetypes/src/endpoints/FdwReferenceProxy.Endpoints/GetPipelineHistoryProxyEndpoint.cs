using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the run history of one pipeline to the ETL server.</summary>
public sealed class GetPipelineHistoryProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="GetPipelineHistoryProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public GetPipelineHistoryProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<GetPipelineHistoryProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/pipelines/{Name}/history", "pipelines:read", "etl/pipelines/{Name}/history",
            "Get the run history of one pipeline (proxy)",
            "Forwards to the ETL server, which returns the execution history of the named pipeline.",
            "EtlOrchestration"))
    {
    }
}
