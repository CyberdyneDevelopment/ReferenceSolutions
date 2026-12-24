using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Fdw.Services.Messaging;
using Fdw.Services.Messaging.Endpoints;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using FdwReferenceProxy.Endpoints.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Proxies the execution list to the ETL server.</summary>
/// <remarks>
/// <para>
/// <c>Fdw.Operations.Endpoints.Executions.ListExecutionsEndpointBase</c> already carries a
/// <c>[TypeOption]</c> and is live on the ETL host at bare <c>GET /executions</c> -- nothing routed
/// it through reference-api. Same raw-forward shape as <see cref="GetEtlExecutionStatusProxyEndpoint"/>
/// (its sibling on the same resource): no typed client exists for this route, so this talks to
/// the pipeline job connection's client directly and forwards the response body/status
/// verbatim rather than round-tripping through a duplicate set of DTOs.
/// </para>
/// <para>
/// With <c>?alerts=ScheduleFailure</c> (FDW-2431) the rows the ETL server listed are asked of that kind of alert, and each row that is one gets an
/// <c>alert</c> property: what the caller may do to it and what has been done. That is the one change to the relayed body.
/// </para>
/// </remarks>
public sealed class ListExecutionsProxyEndpoint : Endpoint<ListExecutionsProxyRequest>
{
    private readonly IPipelineJobClientProvider _jobClients;
    private readonly IAlertActionService _alerts;
    private readonly ILogger<ListExecutionsProxyEndpoint> _logger;

    /// <summary>Initializes a new instance of the <see cref="ListExecutionsProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="alerts">Answers what each listed run allows the caller as an alert.</param>
    /// <param name="logger">The logger.</param>
    public ListExecutionsProxyEndpoint(IPipelineJobClientProvider jobClients, IAlertActionService alerts, ILogger<ListExecutionsProxyEndpoint> logger)
    {
        _jobClients = jobClients;
        _alerts = alerts;
        _logger = logger;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Get("/etl/executions");
        Policies("pipelines:read");
        Summary(s =>
        {
            s.Summary = "List executions (proxy)";
            s.Description = "Forwards to the ETL server, which owns execution tracking. alerts names a kind of alert (such as ScheduleFailure): each row that is an alert of that kind then carries an alert property with what the caller may do to it.";
        });
        Tags("EtlOrchestration");
    }

    /// <inheritdoc/>
    public override async Task HandleAsync(ListExecutionsProxyRequest req, CancellationToken ct)
    {
        var query = new Dictionary<string, string?>();
        if (req.Page.HasValue) query["page"] = req.Page.Value.ToString(CultureInfo.InvariantCulture);
        if (req.PageSize.HasValue) query["pageSize"] = req.PageSize.Value.ToString(CultureInfo.InvariantCulture);
        if (!string.IsNullOrWhiteSpace(req.ItemType)) query["itemType"] = req.ItemType;
        if (!string.IsNullOrWhiteSpace(req.State)) query["state"] = req.State;
        if (!string.IsNullOrWhiteSpace(req.CorrelationId)) query["correlationId"] = req.CorrelationId;
        if (req.RootId.HasValue) query["rootId"] = req.RootId.Value.ToString();
        var path = QueryHelpers.AddQueryString("executions", query);

        ProxyLog.ProxyRequest(_logger, "GET", "Etl", path);

        var reached = await _jobClients.GetDefaultHttpClient(ct).ConfigureAwait(false);
        if (!reached.IsSuccess || reached.Value is not { } client)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(reached, HttpContext)).ConfigureAwait(false);
            return;
        }

        var sent = await EtlUpstreamCall.Send(
            () => client.GetAsync(path, ct), _logger, ProxyLog.ListExecutionsProxyFailedToProxyRequestTo, ct).ConfigureAwait(false);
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
            else if (!string.IsNullOrWhiteSpace(req.Alerts))
            {
                var withAlerts = await AlertListFields.Attach(_alerts, req.Alerts, body, _logger, ct).ConfigureAwait(false);
                if (withAlerts.IsFailure)
                {
                    var (status, problem) = ResultHttpStatusMapper.Map(withAlerts, HttpContext);
                    await Send.ResultAsync(TypedResults.Json(problem, statusCode: status)).ConfigureAwait(false);
                    return;
                }

                body = withAlerts.Value!;
            }

            await UpstreamPassThrough.Relay(HttpContext, response, body, ct).ConfigureAwait(false);
        }
    }
}
