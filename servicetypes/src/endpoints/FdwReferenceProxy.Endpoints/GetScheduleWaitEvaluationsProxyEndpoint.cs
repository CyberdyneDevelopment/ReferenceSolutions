using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

public sealed class GetScheduleWaitEvaluationsProxyEndpoint : EtlRelayEndpointBase
{
    public GetScheduleWaitEvaluationsProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<GetScheduleWaitEvaluationsProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/wait-evaluations/schedules/{name}", "pipelines:read", "etl/wait-evaluations/schedules/{name}",
            "Read the evaluations on waiting runs a schedule states (proxy)",
            "Forwards to the ETL server, which holds the evaluations on waiting runs. Answers the mode (Inherit, Own or None) and the evaluations a schedule states.",
            "EtlOrchestration"))
    {
    }
}
