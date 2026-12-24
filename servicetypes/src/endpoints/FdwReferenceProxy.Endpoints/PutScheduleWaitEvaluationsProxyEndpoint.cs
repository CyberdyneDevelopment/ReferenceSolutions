using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

public sealed class PutScheduleWaitEvaluationsProxyEndpoint : EtlRelayEndpointBase
{
    public PutScheduleWaitEvaluationsProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<PutScheduleWaitEvaluationsProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.PATCH, "/etl/wait-evaluations/schedules/{name}", "pipelines:write", "etl/wait-evaluations/schedules/{name}",
            "State the evaluations on waiting runs a schedule states (proxy)",
            "Forwards to the ETL server, which holds the evaluations on waiting runs. Answers the mode (Inherit, Own or None) and the evaluations a schedule states.",
            "EtlOrchestration"))
    {
    }
}
