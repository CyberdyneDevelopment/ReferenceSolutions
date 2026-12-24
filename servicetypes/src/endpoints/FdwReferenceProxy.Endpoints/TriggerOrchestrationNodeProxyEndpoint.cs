using System.Net.Http;
using System.Net.Http.Json;
using Fdw.Services.Etl.Projects.Clients;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Microsoft.Extensions.Logging;
using FdwReferenceProxy.Endpoints.Logging;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Proxies an orchestration-node trigger to the ETL server.</summary>
public sealed class TriggerOrchestrationNodeProxyEndpoint : Endpoint<TriggerOrchestrationNodeProxyRequest>
{
    private readonly IPipelineJobClientProvider _jobClients;
    private readonly ILogger<TriggerOrchestrationNodeProxyEndpoint> _logger;

    /// <summary>Initializes a new instance of the <see cref="TriggerOrchestrationNodeProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public TriggerOrchestrationNodeProxyEndpoint(
        IPipelineJobClientProvider jobClients,
        ILogger<TriggerOrchestrationNodeProxyEndpoint> logger)
    {
        _jobClients = jobClients;
        _logger = logger;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Post("/etl/trigger/{type}");
        Policies("pipelines:execute");
        Summary(s =>
        {
            s.Summary = "Trigger an orchestration node (proxy)";
            s.Description = "Forwards the trigger to the ETL server, which owns the orchestration queue.";
        });
        Tags("EtlOrchestration");
    }

    /// <inheritdoc/>
    public override async Task HandleAsync(TriggerOrchestrationNodeProxyRequest req, CancellationToken ct)
    {
        ProxyLog.ProxyRequest(_logger, "POST", "Etl", $"etl/trigger/{req.Type}");

        var reached = await _jobClients.GetDefaultHttpClient(ct).ConfigureAwait(false);
        if (!reached.IsSuccess || reached.Value is not { } client)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(reached, HttpContext)).ConfigureAwait(false);
            return;
        }

        var sent = await EtlUpstreamCall.Send(
            // Why a body (FDW-899): the trigger endpoint resolves its target from Id/Name and records the TriggerSource; posting nothing was refused on every call.
            () => client.PostAsJsonAsync($"etl/trigger/{req.Type}", new TriggerRequest
            {
                Id = req.Id,
                Name = req.Name,
                ParentPath = req.ParentPath,
                TriggerSource = req.TriggerSource,
            }, ct),
            _logger, ProxyLog.TriggerOrchestrationNodeProxyFailedToProxyRequestTo, ct).ConfigureAwait(false);
        if (!sent.IsSuccess || sent.Value is not { } response)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(sent, HttpContext)).ConfigureAwait(false);
            return;
        }

        await SendUpstream(response, ct).ConfigureAwait(false);
    }

    private async Task SendUpstream(HttpResponseMessage response, CancellationToken ct)
    {
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            ProxyLog.ProxyFailed(_logger, "Etl", $"status {(int)response.StatusCode}");

        await UpstreamPassThrough.Relay(HttpContext, response, body, ct).ConfigureAwait(false);
    }
}
