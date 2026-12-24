using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

public sealed class PutServerWaitEvaluationsProxyEndpoint : EtlRelayEndpointBase
{
    public PutServerWaitEvaluationsProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<PutServerWaitEvaluationsProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.PATCH, "/etl/wait-evaluations/server", "pipelines:write", "etl/wait-evaluations/server",
            "State the evaluations on waiting runs the server states (proxy)",
            "Forwards to the ETL server, which holds the evaluations on waiting runs. Answers the mode (Inherit, Own or None) and the evaluations the server states.",
            "EtlOrchestration"))
    {
    }
}
