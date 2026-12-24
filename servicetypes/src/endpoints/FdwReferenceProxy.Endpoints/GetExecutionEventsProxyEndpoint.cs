using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Get the events of an execution (proxy).</summary>
[ExcludeFromCodeCoverage]
public sealed class GetExecutionEventsProxyEndpoint : EndpointWithoutRequest
{
    private readonly IPipelineJobClientProvider _jobClients;
    private readonly ILogger<GetExecutionEventsProxyEndpoint> _logger;

    /// <summary>Initializes a new instance of the <see cref="GetExecutionEventsProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger for this endpoint.</param>
    public GetExecutionEventsProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<GetExecutionEventsProxyEndpoint> logger)
    {
        _jobClients = jobClients;
        _logger = logger;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Get("/etl/executions/{id}/events");
        Policies("pipelines:read");
        Summary(s =>
        {
            s.Summary = "Get the events of an execution (proxy)";
            s.Description = "Forwards to the ETL server, which owns executions. For the stage of a graph pipeline the events say when each component started and ended and how many rows crossed each link.";
        });
        Tags("EtlOrchestration");
    }

    /// <inheritdoc/>
    public override async Task HandleAsync(CancellationToken ct)
    {
        var relayed = await EtlGetForwarder.Forward(HttpContext, _jobClients, _logger, $"executions/{Route<Guid>("id")}/events", FdwReferenceProxyAnswerLog.GetExecutionEventsProxyFailedToProxyRequestTo, ct).ConfigureAwait(false);
        if (!relayed.IsSuccess)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(relayed, HttpContext)).ConfigureAwait(false);
        }
    }
}
