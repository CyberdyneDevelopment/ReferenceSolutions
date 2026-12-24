using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using FdwReferenceProxy.Endpoints.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace FdwReferenceProxy.Endpoints;

/// <summary>
/// Passes a GET the API host receives on to the scheduler host and answers the caller exactly what the scheduler answered (FDW-8485): the scheduler's own route
/// takes the search, the ids, the sort and the page, and answers the page, so the API host forwards the caller's query as sent and invents no list shape of its own.
/// </summary>
/// <remarks>
/// The scheduler's twin of <see cref="EtlGetForwarder"/>: its own HTTP client, and its own coded messages for a host that cannot be reached and one that does not answer
/// in time, which the caller is told apart from an answer.
/// </remarks>
public static class SchedulerGetForwarder
{
    // The name the scheduler client type registers its HTTP client under (ScheduleClientType); the relay takes that client so the scheduler is reached as the typed client reaches it.
    internal const string ClientName = "ScheduleClient";

    /// <summary>Forwards the caller's GET, with its query string as sent, and writes the scheduler's answer to the caller.</summary>
    /// <param name="httpContext">The caller's request, whose response is written.</param>
    /// <param name="factory">The HTTP client factory.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="path">The scheduler's route, relative to its API root.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Success once the scheduler's answer is written, or a failure, with nothing written, when the scheduler was not reached or did not answer in time.</returns>
    public static async Task<IGenericResult> Forward(
        HttpContext httpContext, IHttpClientFactory factory, ILogger logger, string path, CancellationToken cancellationToken = default)
    {
        var target = string.Concat(path, httpContext.Request.QueryString.Value);
        ProxyLog.ProxyRequest(logger, "GET", "Scheduler", target);

        var sent = await Send(factory.CreateClient(ClientName), target, logger, cancellationToken).ConfigureAwait(false);
        if (!sent.IsSuccess || sent.Value is not { } response)
        {
            return sent;
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                ProxyLog.ProxyFailed(logger, "Scheduler", $"status {(int)response.StatusCode}");

            await UpstreamPassThrough.Relay(httpContext, response, body, cancellationToken).ConfigureAwait(false);
        }

        return GenericResult.Success();
    }

    private static async Task<IGenericResult<HttpResponseMessage>> Send(HttpClient client, string target, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            return GenericResult<HttpResponseMessage>.Success(await client.GetAsync(target, cancellationToken).ConfigureAwait(false));
        }
        // Why the filter: HttpClient reports its timeout as a cancellation that holds a TimeoutException. A caller's own cancel is not caught here, even when it falls together with the timeout.
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException && !cancellationToken.IsCancellationRequested)
        {
            ProxyLog.ProxyFailed(logger, "Scheduler", ex.Message);
            return GenericResult<HttpResponseMessage>.Failure(FdwReferenceProxyAnswerLog.SchedulerServerDidNotAnswerInTime(logger));
        }
        catch (HttpRequestException ex)
        {
            ProxyLog.ProxyFailed(logger, "Scheduler", ex.Message);
            return GenericResult<HttpResponseMessage>.Failure(FdwReferenceProxyAnswerLog.ListSchedulesProxyFailedToProxyRequestTo(logger));
        }
    }
}
