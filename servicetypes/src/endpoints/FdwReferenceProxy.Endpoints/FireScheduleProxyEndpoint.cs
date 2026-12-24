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
/// Proxy endpoint to fire a schedule now on SchedulerServer (FDW-8219).
/// POST /api/v1/schedules/{name}/fire -> SchedulerServer POST /api/v1/schedules/{name}/fire
/// </summary>
/// <remarks>
/// Why 202 with no body: the scheduler queues the fire and the run's outcome is the schedule's history. A refusal (not found, disabled, not ready,
/// no single scheduler) is answered with the scheduler's own code.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class FireScheduleProxyEndpoint : Endpoint<ScheduleNameProxyRequest>
{
    private readonly IScheduleClient _client;
    private readonly ILogger<FireScheduleProxyEndpoint> _logger;

    /// <summary>Initializes a new instance of the <see cref="FireScheduleProxyEndpoint"/> class.</summary>
    /// <param name="client">The scheduler client.</param>
    /// <param name="logger">The logger.</param>
    public FireScheduleProxyEndpoint(IScheduleClient client, ILogger<FireScheduleProxyEndpoint> logger)
    {
        _client = client;
        _logger = logger;
    }

    /// <inheritdoc />
    public override void Configure()
    {
        Post("/schedules/{name}/fire");
        Policies("schedules:execute");
        Summary(s =>
        {
            s.Summary = "Fire a schedule now (proxy)";
            s.Description = "Proxies the request to SchedulerServer to fire an enabled schedule now, whatever its kind.";
        });
        Tags("Schedules");
    }

    /// <inheritdoc />
    public override async Task HandleAsync(ScheduleNameProxyRequest req, CancellationToken ct)
    {
        ProxyLog.ProxyRequest(_logger, "POST", "Scheduler", $"schedules/{req.Name}/fire");

        var result = await _client.FireSchedule(req.Name, ct).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            ProxyLog.ProxyFailed(_logger, "Scheduler", result.CurrentMessage);
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(result, HttpContext)).ConfigureAwait(false);
            return;
        }

        ProxyLog.ProxyResponse(_logger, "Scheduler", 202);
        await Send.ResultAsync(TypedResults.Accepted((string?)null)).ConfigureAwait(false);
    }
}
