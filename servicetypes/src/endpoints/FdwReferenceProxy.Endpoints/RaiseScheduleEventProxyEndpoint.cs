using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Fdw.Services.Scheduling.Clients.Abstractions;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using FdwReferenceProxy.Endpoints.Logging;

namespace FdwReferenceProxy.Endpoints;

/// <summary>
/// Proxy endpoint to raise a schedule event on SchedulerServer (FDW-8220).
/// POST /api/v1/schedules/events/{eventName} -> SchedulerServer POST /api/v1/schedules/events/{eventName}
/// </summary>
/// <remarks>
/// Why 202 with the scheduler's answer: the fires are queued, and the answer says which schedules the event fired and which it could not.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class RaiseScheduleEventProxyEndpoint : Endpoint<RaiseScheduleEventProxyRequest, ScheduleEventAnswer>
{
    private readonly IScheduleClient _client;
    private readonly ILogger<RaiseScheduleEventProxyEndpoint> _logger;

    /// <summary>Initializes a new instance of the <see cref="RaiseScheduleEventProxyEndpoint"/> class.</summary>
    /// <param name="client">The scheduler client.</param>
    /// <param name="logger">The logger.</param>
    public RaiseScheduleEventProxyEndpoint(IScheduleClient client, ILogger<RaiseScheduleEventProxyEndpoint> logger)
    {
        _client = client;
        _logger = logger;
    }

    /// <inheritdoc />
    public override void Configure()
    {
        Post("/schedules/events/{eventName}");
        Policies("schedules:execute");
        Summary(s =>
        {
            s.Summary = "Raise a schedule event (proxy)";
            s.Description = "Proxies the request to SchedulerServer to fire every enabled Event schedule waiting for the event.";
        });
        Tags("Schedules");
    }

    /// <inheritdoc />
    public override async Task HandleAsync(RaiseScheduleEventProxyRequest req, CancellationToken ct)
    {
        ProxyLog.ProxyRequest(_logger, "POST", "Scheduler", $"schedules/events/{req.EventName}");

        var result = await _client.RaiseScheduleEvent(req.EventName, ct).ConfigureAwait(false);
        if (!result.IsSuccess || result.Value is not { } answer)
        {
            ProxyLog.ProxyFailed(_logger, "Scheduler", result.CurrentMessage);
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(result, HttpContext)).ConfigureAwait(false);
            return;
        }

        ProxyLog.ProxyResponse(_logger, "Scheduler", 202);
        await Send.ResultAsync(TypedResults.Accepted((string?)null, answer)).ConfigureAwait(false);
    }
}
