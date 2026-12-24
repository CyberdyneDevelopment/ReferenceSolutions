using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

public sealed class GetPipelineWaitEvaluationsProxyEndpoint : EtlRelayEndpointBase
{
    public GetPipelineWaitEvaluationsProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<GetPipelineWaitEvaluationsProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/wait-evaluations/pipelines/{name}", "pipelines:read", "etl/wait-evaluations/pipelines/{name}",
            "Read the evaluations on waiting runs a pipeline states (proxy)",
            "Forwards to the ETL server, which holds the evaluations on waiting runs. Answers the mode (Inherit, Own or None) and the evaluations a pipeline states.",
            "EtlOrchestration"))
    {
    }
}
