using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Get what a run did (proxy).</summary>
[ExcludeFromCodeCoverage]
public sealed class GetExecutionTrackingProxyEndpoint : EndpointWithoutRequest
{
    private readonly IPipelineJobClientProvider _jobClients;
    private readonly ILogger<GetExecutionTrackingProxyEndpoint> _logger;

    /// <summary>Initializes a new instance of the <see cref="GetExecutionTrackingProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger for this endpoint.</param>
    public GetExecutionTrackingProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<GetExecutionTrackingProxyEndpoint> logger)
    {
        _jobClients = jobClients;
        _logger = logger;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Get("/etl/executions/{id}/tracking");
        Policies("pipelines:read");
        Summary(s =>
        {
            s.Summary = "Get what a run did (proxy)";
            s.Description = "Forwards to the ETL server, which owns executions. Returns the rows read, written and rejected, the size moved and the run time of the run, each stage and each component. A figure the run's records do not hold is null.";
        });
        Tags("EtlOrchestration");
    }

    /// <inheritdoc/>
    public override async Task HandleAsync(CancellationToken ct)
    {
        var relayed = await EtlGetForwarder.Forward(HttpContext, _jobClients, _logger, $"executions/{Route<Guid>("id")}/tracking", FdwReferenceProxyAnswerLog.GetExecutionTrackingProxyFailedToProxyRequestTo, ct).ConfigureAwait(false);
        if (!relayed.IsSuccess)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(relayed, HttpContext)).ConfigureAwait(false);
        }
    }
}
