using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Microsoft.Extensions.Logging;

namespace FdwReferenceProxy.Endpoints;

/// <summary>
/// Proxy endpoint to list schedules from SchedulerServer.
/// GET /api/v1/schedules → SchedulerServer GET /api/v1/schedules
/// </summary>
/// <remarks>
/// A relay (FDW-8485): the whole query the caller sent (search, ids, sort, page, tag) goes to the scheduler as sent, and the caller is answered what the scheduler answered, its page
/// and the schedules it left out included. The proxy has no list shape of its own: it used to pass on only the tag and answer a bare array, so a search was ignored.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class GetSchedulesProxyEndpoint : EndpointWithoutRequest
{
    private readonly IHttpClientFactory _factory;
    private readonly ILogger<GetSchedulesProxyEndpoint> _logger;

    public GetSchedulesProxyEndpoint(IHttpClientFactory factory, ILogger<GetSchedulesProxyEndpoint> logger)
    {
        _factory = factory;
        _logger = logger;
    }

    public override void Configure()
    {
        Get("/schedules");
        Policies("schedules:read");
        Summary(s =>
        {
            s.Summary = "List schedules (proxy)";
            s.Description = "Forwards the whole query to SchedulerServer and answers its page: the schedules, skip, take, totalCount, hasMore and the schedules it left out.";
        });
        Tags("Schedules");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var relayed = await SchedulerGetForwarder.Forward(HttpContext, _factory, _logger, "schedules", ct).ConfigureAwait(false);
        if (!relayed.IsSuccess)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(relayed, HttpContext)).ConfigureAwait(false);
        }
    }
}
