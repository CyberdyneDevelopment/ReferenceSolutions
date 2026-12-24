using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Pipelines.Endpoints;
using Fdw.Services.Pipelines.Notifications;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>
/// Receives the pipeline events of one tick relayed in one request from a host that serves no hub (the ETL host) and broadcasts
/// each, in order, to the hub groups through this host's own broadcaster.
/// POST /api/v1/pipelines/events/batch
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class PipelineEventBatchEndpoint : PipelineEventBatchEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="PipelineEventBatchEndpoint"/> class.</summary>
    public PipelineEventBatchEndpoint(IPipelineStatusBroadcaster broadcaster, ILogger<PipelineEventBatchEndpoint> logger)
        : base(broadcaster, logger ?? NullLogger<PipelineEventBatchEndpoint>.Instance)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Summary(s =>
        {
            s.Summary = "Relay a batch of pipeline events to the hub";
            s.Description = "Receives the pipeline events of one tick from a host that serves no hub and broadcasts each, in order, to the pipeline hub groups.";
        });
        Tags("Pipelines");
    }
}
