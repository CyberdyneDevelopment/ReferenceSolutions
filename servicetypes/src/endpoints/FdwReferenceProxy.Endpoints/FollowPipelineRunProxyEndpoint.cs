using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the read of a run's pieces after a sequence from the ETL server (FDW-7486).</summary>
/// <remarks>
/// Why nothing is kept here: the caller's <c>after</c> and <c>take</c> reach the ETL server as sent, and the relay reads the ETL server's answer whole
/// before it sends any of it, so the resume rule of the ETL route (FDW-6140) holds through this one: an answer that breaks off part way is answered as a
/// failure with no piece of it, and the caller asks again from the same sequence. A piece is also pushed to the person's hub group on this host through
/// <c>POST /pipelines/events</c>.
/// </remarks>
public sealed class FollowPipelineRunProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="FollowPipelineRunProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public FollowPipelineRunProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<FollowPipelineRunProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/pipeline-runs/{ExecutionId}/stream", "pipelines:read", "pipeline-runs/{ExecutionId}/stream",
            "Follow a run (proxy)",
            "Forwards to the ETL server, which keeps the pieces a run gives the person it is for. Answers the pieces after the sequence in after, in order, at most take of them. Ask again from the last sequence after a dropped connection.",
            "EtlOrchestration"))
    {
    }
}
