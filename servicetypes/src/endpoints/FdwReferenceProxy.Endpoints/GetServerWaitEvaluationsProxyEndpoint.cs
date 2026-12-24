using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

public sealed class GetServerWaitEvaluationsProxyEndpoint : EtlRelayEndpointBase
{
    public GetServerWaitEvaluationsProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<GetServerWaitEvaluationsProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/wait-evaluations/server", "pipelines:read", "etl/wait-evaluations/server",
            "Read the evaluations on waiting runs the server states (proxy)",
            "Forwards to the ETL server, which holds the evaluations on waiting runs. Answers the mode (Inherit, Own or None) and the evaluations the server states.",
            "EtlOrchestration"))
    {
    }
}
