using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the signed-in person's open answer requests from the ETL server (FDW-7486).</summary>
public sealed class ListAnswerRequestsProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListAnswerRequestsProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public ListAnswerRequestsProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<ListAnswerRequestsProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/answer-requests", "pipelines:answer", "answer-requests",
            "List my open answer requests (proxy)",
            "Forwards to the ETL server, which keeps the answer requests of runs. Answers the signed-in person's own open requests, oldest first.",
            "EtlOrchestration"))
    {
    }
}
