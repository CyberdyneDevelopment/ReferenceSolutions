using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Microsoft.Extensions.Logging;
using FdwReferenceProxy.Endpoints.Logging;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Proxies an ETL execution status read to the ETL server.</summary>
public sealed class GetEtlExecutionStatusProxyEndpoint : Endpoint<EtlExecutionProxyRequest>
{
    private readonly IPipelineJobClientProvider _jobClients;
    private readonly ILogger<GetEtlExecutionStatusProxyEndpoint> _logger;

    /// <summary>Initializes a new instance of the <see cref="GetEtlExecutionStatusProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public GetEtlExecutionStatusProxyEndpoint(
        IPipelineJobClientProvider jobClients,
        ILogger<GetEtlExecutionStatusProxyEndpoint> logger)
    {
        _jobClients = jobClients;
        _logger = logger;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Get("/etl/executions/{id}");
        Policies("pipelines:read");
        Summary(s =>
        {
            s.Summary = "Get ETL execution status (proxy)";
            s.Description = "Forwards to the ETL server, which owns the execution status tree.";
        });
        Tags("EtlOrchestration");
    }

    /// <inheritdoc/>
    public override async Task HandleAsync(EtlExecutionProxyRequest req, CancellationToken ct)
    {
        ProxyLog.ProxyRequest(_logger, "GET", "Etl", $"executions/{req.Id}");

        var reached = await _jobClients.GetDefaultHttpClient(ct).ConfigureAwait(false);
        if (!reached.IsSuccess || reached.Value is not { } client)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(reached, HttpContext)).ConfigureAwait(false);
            return;
        }

        var sent = await EtlUpstreamCall.Send(
            () => client.GetAsync($"executions/{req.Id}", ct), _logger, ProxyLog.GetEtlExecutionStatusProxyFailedToProxyRequestTo, ct).ConfigureAwait(false);
        if (!sent.IsSuccess || sent.Value is not { } response)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(sent, HttpContext)).ConfigureAwait(false);
            return;
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                ProxyLog.ProxyFailed(_logger, "Etl", $"status {(int)response.StatusCode}");

            await UpstreamPassThrough.Relay(HttpContext, response, body, ct).ConfigureAwait(false);
        }
    }
}
