using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays a person's answer to an answer request to the ETL server (FDW-7486).</summary>
public sealed class SubmitAnswerProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="SubmitAnswerProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public SubmitAnswerProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<SubmitAnswerProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.POST, "/etl/answer-requests/{Id}/answer", "pipelines:answer", "answer-requests/{Id}/answer",
            "Answer an answer request (proxy)",
            "Forwards to the ETL server, which keeps the answer requests of runs and starts the continuation once. A request that was answered, has expired or belongs to someone else is refused and starts nothing.",
            "EtlOrchestration"))
    {
    }
}
