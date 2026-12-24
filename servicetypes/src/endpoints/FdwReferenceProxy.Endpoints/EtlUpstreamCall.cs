using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FdwReferenceProxy.Endpoints.Logging;
using Fdw.Messages;
using Fdw.Results;
using Microsoft.Extensions.Logging;

namespace FdwReferenceProxy.Endpoints;

/// <summary>
/// Sends the one request a relay makes to the ETL server and tells apart the three ways it can end without an answer (FDW-8013). A caller who has gone away is a cancel, which passes up and is never a failure.
/// A server that does not answer within the client's timeout is a coded failure that says so (HTTP 504). A server that cannot be reached, or whose answer breaks off, is the relay's own coded failure (HTTP 502).
/// No other exception is caught.
/// </summary>
internal static class EtlUpstreamCall
{
    /// <summary>Sends the request.</summary>
    /// <param name="send">Sends the request with the ETL server's client, under <paramref name="cancellationToken"/>, reading the whole answer.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="notReached">The relay's own message for a server that cannot be reached.</param>
    /// <param name="cancellationToken">The request's own token, cancelled when the caller goes away.</param>
    /// <returns>The server's answer, whatever its status, which the caller disposes; or the coded failure.</returns>
    public static async Task<IGenericResult<HttpResponseMessage>> Send(
        Func<Task<HttpResponseMessage>> send, ILogger logger, Func<ILogger, IGenericMessage> notReached, CancellationToken cancellationToken = default)
    {
        try
        {
            return GenericResult<HttpResponseMessage>.Success(await send().ConfigureAwait(false));
        }
        // Why the filter: HttpClient reports its timeout as a cancellation that holds a TimeoutException. A caller's own cancel is not caught here, even when it falls together with the timeout.
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException && !cancellationToken.IsCancellationRequested)
        {
            ProxyLog.ProxyFailed(logger, "Etl", ex.Message);
            return GenericResult<HttpResponseMessage>.Failure(FdwReferenceProxyAnswerLog.EtlServerDidNotAnswerInTime(logger));
        }
        catch (HttpRequestException ex)
        {
            ProxyLog.ProxyFailed(logger, "Etl", ex.Message);
            return GenericResult<HttpResponseMessage>.Failure(notReached(logger));
        }
    }
}
