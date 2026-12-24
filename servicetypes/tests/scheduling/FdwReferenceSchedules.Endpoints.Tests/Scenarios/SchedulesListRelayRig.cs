using System.Net;
using System.Text;
using FdwReferenceProxy.Endpoints;
using Fdw.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSchedules.Endpoints.Tests.Scenarios;

/// <summary>The scheduler host stood in by a handler, the API host's call to it, and what the call wrote to the caller (FDW-8485).</summary>
internal sealed class SchedulesListRelayRig
{
    private Func<HttpRequestMessage, HttpResponseMessage>? _respond;

    /// <summary>Gets the client name the relay asked its factory for.</summary>
    public string? AskedFor { get; private set; }

    /// <summary>Gets the request the scheduler was sent.</summary>
    public HttpRequestMessage? Seen { get; private set; }

    /// <summary>Gets the context of the caller's request, whose response the relay writes.</summary>
    public DefaultHttpContext Caller { get; } = new() { Response = { Body = new MemoryStream() } };

    /// <summary>Gets the answer of the relay.</summary>
    public IGenericResult? Relayed { get; private set; }

    /// <summary>Has the scheduler answer with a status, a content type and a body.</summary>
    /// <param name="status">The status.</param>
    /// <param name="contentType">The content type.</param>
    /// <param name="body">The body.</param>
    public void SchedulerAnswers(int status, string contentType, string body)
        => _respond = _ => new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body, Encoding.UTF8, contentType) };

    /// <summary>Has the scheduler fail the call as a host that cannot be reached does.</summary>
    public void SchedulerCannotBeReached() => _respond = _ => throw new HttpRequestException("connection refused");

    /// <summary>Has the scheduler fail the call as a client does when its timeout passes.</summary>
    public void SchedulerDoesNotAnswerInTime() => _respond = _ => throw new TaskCanceledException("timeout", new TimeoutException());

    /// <summary>Lists schedules through the relay, with the query the caller sent.</summary>
    /// <param name="query">The query string with its leading question mark, or empty.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that ends when the relay has answered.</returns>
    public async Task ListWith(string query, CancellationToken cancellationToken)
    {
        Caller.Request.QueryString = new QueryString(query);
        Relayed = await SchedulerGetForwarder.Forward(Caller, new Factory(this), NullLogger.Instance, "schedules", cancellationToken);
    }

    /// <summary>Reads what the relay wrote to the caller.</summary>
    /// <returns>The response body.</returns>
    public string Written()
    {
        Caller.Response.Body.Position = 0;
        return new StreamReader(Caller.Response.Body, Encoding.UTF8).ReadToEnd();
    }

    private sealed class Handler(SchedulesListRelayRig rig) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            rig.Seen = request;
            return Task.FromResult(rig._respond.ShouldNotBeNull("the scenario states how the scheduler answers")(request));
        }
    }

    private sealed class Factory(SchedulesListRelayRig rig) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            rig.AskedFor = name;
            return new HttpClient(new Handler(rig), disposeHandler: true) { BaseAddress = new Uri("http://scheduler.test/api/v1/") };
        }
    }
}
