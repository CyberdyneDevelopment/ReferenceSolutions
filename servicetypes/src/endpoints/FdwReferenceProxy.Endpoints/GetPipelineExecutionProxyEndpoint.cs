using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays one run from the run history to the ETL server.</summary>
public sealed class GetPipelineExecutionProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="GetPipelineExecutionProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public GetPipelineExecutionProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<GetPipelineExecutionProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/history/{ExecutionId}", "pipelines:read", "etl/history/{ExecutionId}",
            "Get the details of a pipeline run (proxy)",
            "Forwards to the ETL server, which returns the details of one pipeline execution by its execution ID.",
            "EtlOrchestration"))
    {
    }
}
