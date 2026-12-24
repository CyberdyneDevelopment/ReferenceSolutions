using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Get the child executions of an execution (proxy).</summary>
[ExcludeFromCodeCoverage]
public sealed class GetExecutionChildrenProxyEndpoint : EndpointWithoutRequest
{
    private readonly IPipelineJobClientProvider _jobClients;
    private readonly ILogger<GetExecutionChildrenProxyEndpoint> _logger;

    /// <summary>Initializes a new instance of the <see cref="GetExecutionChildrenProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger for this endpoint.</param>
    public GetExecutionChildrenProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<GetExecutionChildrenProxyEndpoint> logger)
    {
        _jobClients = jobClients;
        _logger = logger;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Get("/etl/executions/{id}/children");
        Policies("pipelines:read");
        Summary(s =>
        {
            s.Summary = "Get the child executions of an execution (proxy)";
            s.Description = "Forwards to the ETL server, which owns executions. For a run of a graph pipeline the children are its stages.";
        });
        Tags("EtlOrchestration");
    }

    /// <inheritdoc/>
    public override async Task HandleAsync(CancellationToken ct)
    {
        var relayed = await EtlGetForwarder.Forward(HttpContext, _jobClients, _logger, $"executions/{Route<Guid>("id")}/children", FdwReferenceProxyAnswerLog.GetExecutionChildrenProxyFailedToProxyRequestTo, ct).ConfigureAwait(false);
        if (!relayed.IsSuccess)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(relayed, HttpContext)).ConfigureAwait(false);
        }
    }
}
