using System.Net;
using System.Text;
using Fdw.Results;
using FdwReferenceProxy.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSchedules.Endpoints.Tests;

/// <summary>
/// FDW-10109: an answer of the ETL host relayed through a real Kestrel server. Kestrel refuses any write to a response that takes no body, which neither a
/// <see cref="DefaultHttpContext"/> nor a test server does, so only a real server shows that a 204 is relayed without an exception.
/// </summary>
public sealed class EtlRelayOnAWebServerTests
{
    private sealed class Handler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(status);
            if (body.Length > 0)
                response.Content = new StringContent(body, Encoding.UTF8, "application/json");
            return Task.FromResult(response);
        }
    }

    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    [InlineData(HttpStatusCode.NoContent, "")]
    [InlineData(HttpStatusCode.OK, "")]
    [InlineData(HttpStatusCode.OK, "{\"name\":\"a\"}")]
    [InlineData(HttpStatusCode.NotFound, "{\"title\":\"missing\"}")]
    public async Task TheAnswerOfTheEtlHostReachesTheCallerAsItWas(HttpStatusCode status, string body)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        IGenericResult? relayed = null;
        using var upstream = new Handler(status, body);
        var clients = new StatedJobClients(upstream);

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var app = builder.Build();
        app.Run(async context =>
        {
            relayed = await EtlForwarder.Forward(
                context, clients, NullLogger.Instance, HttpMethod.Delete, "webhooks/a", FdwReferenceProxyAnswerLog.WebhookProxyFailedToProxyRequestTo, context.RequestAborted);
        });
        await app.StartAsync(cancellationToken);

        using var caller = new HttpClient();
        using var answer = await caller.DeleteAsync(new Uri(app.Urls.Single()), cancellationToken);

        var text = await answer.Content.ReadAsStringAsync(cancellationToken);

        // Why the server is stopped before the relay is read: a 204 reaches the caller before the relay has ended, and stopping waits for it.
        await app.StopAsync(cancellationToken);

        relayed.ShouldNotBeNull("the relay threw").IsSuccess.ShouldBeTrue(relayed.CurrentMessage);
        answer.StatusCode.ShouldBe(status);
        text.ShouldBe(body);
    }
}
