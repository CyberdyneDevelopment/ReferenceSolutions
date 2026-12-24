using System.Net;
using System.Text;
using FastEndpoints;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Messaging;
using Fdw.Services.Pipelines.Clients.Abstractions;
using FdwReferenceProxy.Endpoints;
using FdwReferenceProxy.Endpoints.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSchedules.Endpoints.Tests;

/// <summary>
/// FDW-8013: the three ways a relayed call ends without an answer of the ETL host, for the two forwarders and for the three relays that send for themselves. A caller who goes away is a cancel and no
/// failure; a host that does not answer within the client's timeout is a coded failure that says so (504); a host that cannot be reached is the relay's own coded failure (502).
/// </summary>
public sealed class EtlRelayWithoutAnAnswerTests
{
    private const string TimedOut = "RSTPROXYANSWERS-110001";

    private static readonly string[] SelfSending = ["trigger", "list", "status"];

    private sealed class Handler(Func<CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => respond(cancellationToken);
    }

    private static async Task<HttpResponseMessage> Never(CancellationToken cancellationToken)
    {
        await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK);
    }

    // The real timeout of a real HttpClient, so the exception the relay tells apart is the one the platform throws.
    private static StatedJobClients Slow() => new(new Handler(Never), TimeSpan.FromMilliseconds(50));

    private static StatedJobClients Unreachable() => new(new Handler(_ => throw new HttpRequestException("connection refused")), TimeSpan.FromMinutes(1));

    private static StatedJobClients LeftBy(CancellationTokenSource caller) => new(
        new Handler(async cancellationToken =>
        {
            await caller.CancelAsync();
            return await Never(cancellationToken);
        }),
        TimeSpan.FromMinutes(1));

    private static DefaultHttpContext Context()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static Task<IGenericResult> Forward(bool getForwarder, HttpContext context, IPipelineJobClientProvider clients, CancellationToken cancellationToken) => getForwarder
        ? EtlGetForwarder.Forward(context, clients, NullLogger.Instance, "pipelines", FdwReferenceProxyAnswerLog.GetPipelinesProxyFailedToProxyRequestTo, cancellationToken)
        : EtlForwarder.Forward(context, clients, NullLogger.Instance, HttpMethod.Get, "pipelines", FdwReferenceProxyAnswerLog.GetPipelinesProxyFailedToProxyRequestTo, cancellationToken);

    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AForwardedCallTheEtlHostDoesNotAnswerInTimeIsTheTimeoutFailureAndWritesNothing(bool getForwarder)
    {
        var context = Context();

        var relayed = await Forward(getForwarder, context, Slow(), TestContext.Current.CancellationToken);

        relayed.IsFailure.ShouldBeTrue();
        relayed.Messages.ShouldHaveSingleItem().Code.ShouldBe(TimedOut);
        context.Response.HasStarted.ShouldBeFalse();
        context.Response.Body.Length.ShouldBe(0);
    }

    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AForwardedCallToAnUnreachableEtlHostIsTheCallersOwnFailure(bool getForwarder)
    {
        var relayed = await Forward(getForwarder, Context(), Unreachable(), TestContext.Current.CancellationToken);

        relayed.IsFailure.ShouldBeTrue();
        relayed.Messages.ShouldHaveSingleItem().Code.ShouldBe(FdwReferenceProxyAnswerLog.GetPipelinesProxyFailedToProxyRequestTo(NullLogger.Instance).Code);
    }

    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AForwardedCallWhoseCallerGoesAwayIsACancel(bool getForwarder)
    {
        using var caller = new CancellationTokenSource();

        await Should.ThrowAsync<OperationCanceledException>(() => Forward(getForwarder, Context(), LeftBy(caller), caller.Token));
    }

    private static async Task<(int Status, string Body)> Answered(BaseEndpoint endpoint, Func<Task> handle)
    {
        using var body = new MemoryStream();
        endpoint.HttpContext.Response.Body = body;
        await handle();
        return (endpoint.HttpContext.Response.StatusCode, Encoding.UTF8.GetString(body.ToArray()));
    }

    private static Task<(int Status, string Body)> Call(string relay, IPipelineJobClientProvider clients, CancellationToken cancellationToken)
    {
        if (string.Equals(relay, "trigger", StringComparison.Ordinal))
        {
            var trigger = Factory.Create<TriggerOrchestrationNodeProxyEndpoint>(clients, NullLogger<TriggerOrchestrationNodeProxyEndpoint>.Instance);
            return Answered(trigger, () => trigger.HandleAsync(new TriggerOrchestrationNodeProxyRequest { Type = "project", Name = "Nightly" }, cancellationToken));
        }

        if (string.Equals(relay, "list", StringComparison.Ordinal))
        {
            var list = Factory.Create<ListExecutionsProxyEndpoint>(clients, new Mock<IAlertActionService>(MockBehavior.Strict).Object, NullLogger<ListExecutionsProxyEndpoint>.Instance);
            return Answered(list, () => list.HandleAsync(new ListExecutionsProxyRequest(), cancellationToken));
        }

        var status = Factory.Create<GetEtlExecutionStatusProxyEndpoint>(clients, NullLogger<GetEtlExecutionStatusProxyEndpoint>.Instance);
        return Answered(status, () => status.HandleAsync(new EtlExecutionProxyRequest { Id = Guid.Parse("019f8a10-0000-7000-a000-000000000001") }, cancellationToken));
    }

    private static IGenericMessage NotReached(string relay) => relay switch
    {
        "trigger" => ProxyLog.TriggerOrchestrationNodeProxyFailedToProxyRequestTo(NullLogger.Instance),
        "list" => ProxyLog.ListExecutionsProxyFailedToProxyRequestTo(NullLogger.Instance),
        _ => ProxyLog.GetEtlExecutionStatusProxyFailedToProxyRequestTo(NullLogger.Instance),
    };

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task ARelayThatSendsForItselfAnswersATimeoutWithItsCodeAnd504()
    {
        foreach (var relay in SelfSending)
        {
            var (status, body) = await Call(relay, Slow(), TestContext.Current.CancellationToken);

            status.ShouldBe(504, relay);
            body.ShouldContain(TimedOut, customMessage: relay);
        }
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task ARelayThatSendsForItselfAnswersAnUnreachableEtlHostWithItsOwnCodeAnd502()
    {
        foreach (var relay in SelfSending)
        {
            var (status, body) = await Call(relay, Unreachable(), TestContext.Current.CancellationToken);

            status.ShouldBe(502, relay);
            body.ShouldContain(NotReached(relay).Code!, customMessage: relay);
        }
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task ARelayThatSendsForItselfPassesUpTheCancelOfACallerWhoGoesAway()
    {
        foreach (var relay in SelfSending)
        {
            using var caller = new CancellationTokenSource();

            await Should.ThrowAsync<OperationCanceledException>(() => Call(relay, LeftBy(caller), caller.Token), relay);
        }
    }
}
