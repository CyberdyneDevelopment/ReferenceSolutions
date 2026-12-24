using System.Net;
using System.Text;
using FastEndpoints;
using Fdw.Web.Http.Authentication;
using Fdw.Services.Pipelines.Clients.Abstractions;
using FdwReferenceProxy.Endpoints;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSchedules.Endpoints.Tests;

/// <summary>
/// FDW-7486: reference-api relays the on-request pipeline routes that only the ETL host serves: answer requests, the read of a run's pieces,
/// pipeline offers, the hold on a key and the list of the held keys (FDW-8012). These tests pin what each relay forwards and under which permission (the ones the ETL endpoints
/// declare, so a caller without one is refused by the same rule), that the call goes as the caller, and that an answer comes back as the ETL
/// host sent it.
/// </summary>
public sealed class OnRequestPipelineRelayTests
{
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? Seen { get; private set; }

        public string? SentBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen = request;
            SentBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return respond(request);
        }
    }

    // An answer of the ETL host whose connection drops after its first part.
    private sealed class BreaksOff(string part) : Stream
    {
        private bool _sent;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_sent)
            {
                throw new IOException("the connection was reset");
            }

            _sent = true;
            return Encoding.UTF8.GetBytes(part, 0, part.Length, buffer, offset);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_sent)
            {
                throw new IOException("the connection was reset");
            }

            _sent = true;
            return ValueTask.FromResult(Encoding.UTF8.GetBytes(part, buffer.Span));
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    // The caller's token as the host's provider gives it to the named client: the bearer token the request came with.
    private sealed class CallerToken(HttpContext context) : IAccessTokenProvider
    {
        public Task<string?> GetAccessToken(CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>(context.Request.Headers.Authorization.ToString()["Bearer ".Length..]);
    }

    private static readonly IPipelineJobClientProvider NoCalls = new StatedJobClients(new Handler(_ => throw new InvalidOperationException("A route table test makes no call.")));

    private static readonly (EtlRelayEndpointBase Endpoint, Http Verb, string Route, string Policy, string Upstream)[] Declared =
    [
        (new ListAnswerRequestsProxyEndpoint(NoCalls, NullLogger<ListAnswerRequestsProxyEndpoint>.Instance), Http.GET, "/etl/answer-requests", "pipelines:answer", "answer-requests"),
        (new SubmitAnswerProxyEndpoint(NoCalls, NullLogger<SubmitAnswerProxyEndpoint>.Instance), Http.POST, "/etl/answer-requests/{Id}/answer", "pipelines:answer", "answer-requests/{Id}/answer"),
        (new FollowPipelineRunProxyEndpoint(NoCalls, NullLogger<FollowPipelineRunProxyEndpoint>.Instance), Http.GET, "/etl/pipeline-runs/{ExecutionId}/stream", "pipelines:read", "pipeline-runs/{ExecutionId}/stream"),
        (new ListPipelineOffersProxyEndpoint(NoCalls, NullLogger<ListPipelineOffersProxyEndpoint>.Instance), Http.GET, "/etl/pipelines/{PipelineId}/offers", "pipelines:offer", "pipelines/{PipelineId}/offers"),
        (new AddPipelineOfferProxyEndpoint(NoCalls, NullLogger<AddPipelineOfferProxyEndpoint>.Instance), Http.POST, "/etl/pipelines/{PipelineId}/offers", "pipelines:offer", "pipelines/{PipelineId}/offers"),
        (new RemovePipelineOfferProxyEndpoint(NoCalls, NullLogger<RemovePipelineOfferProxyEndpoint>.Instance), Http.DELETE, "/etl/pipelines/{PipelineId}/offers/{OfferId}", "pipelines:offer", "pipelines/{PipelineId}/offers/{OfferId}"),
        (new PlacePipelineKeyHoldProxyEndpoint(NoCalls, NullLogger<PlacePipelineKeyHoldProxyEndpoint>.Instance), Http.POST, "/etl/pipeline-keys/hold", "pipelines:hold", "pipeline-keys/hold"),
        (new ReleasePipelineKeyHoldProxyEndpoint(NoCalls, NullLogger<ReleasePipelineKeyHoldProxyEndpoint>.Instance), Http.DELETE, "/etl/pipeline-keys/hold", "pipelines:hold", "pipeline-keys/hold"),
        (new ListPipelineKeyHoldsProxyEndpoint(NoCalls, NullLogger<ListPipelineKeyHoldsProxyEndpoint>.Instance), Http.GET, "/etl/pipeline-keys/holds", "pipelines:read", "pipeline-keys/holds"),
    ];

    private static EtlRelay RelayOf<TEndpoint>() where TEndpoint : EtlRelayEndpointBase
        => Declared.Single(d => d.Endpoint is TEndpoint).Endpoint.Relay;

    private static DefaultHttpContext Context(string method, string? body = null, string query = "")
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.QueryString = new QueryString(query);
        if (body is not null)
        {
            var bytes = Encoding.UTF8.GetBytes(body);
            context.Request.Body = new MemoryStream(bytes);
            context.Request.ContentLength = bytes.Length;
        }

        context.Response.Body = new MemoryStream();
        return context;
    }

    private static string Written(DefaultHttpContext context)
    {
        context.Response.Body.Position = 0;
        return new StreamReader(context.Response.Body, Encoding.UTF8).ReadToEnd();
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body, string contentType = "application/json")
        => new(status) { Content = new StringContent(body, Encoding.UTF8, contentType) };

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public void EachRelayDeclaresTheVerbTheRouteThePermissionAndTheUpstreamRouteOfItsEtlEndpoint()
    {
        foreach (var (endpoint, verb, route, policy, upstream) in Declared)
        {
            var name = endpoint.GetType().Name;
            endpoint.Relay.Verb.ShouldBe(verb, name);
            endpoint.Relay.Route.ShouldBe(route, name);
            endpoint.Relay.Policy.ShouldBe(policy, name);
            endpoint.Relay.Upstream.ShouldBe(upstream, name);
        }
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void EachRouteIsTheEtlRouteUnderEtlAndNoTwoShareAVerbAndARoute()
    {
        Declared.Select(d => $"{d.Verb} {d.Route}").Distinct(StringComparer.OrdinalIgnoreCase).Count().ShouldBe(Declared.Length);

        foreach (var (endpoint, _, route, _, upstream) in Declared)
        {
            route.ShouldBe($"/etl/{upstream}", endpoint.GetType().Name);
        }
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task EachCallReachesTheEtlHostWithTheCallersTokenWhichCarriesTheCallersTenant()
    {
        foreach (var (endpoint, verb, _, _, _) in Declared)
        {
            var name = endpoint.GetType().Name;
            var upstream = new Handler(_ => Json(HttpStatusCode.OK, "{}"));
            var context = Context(verb.ToString());
            context.Request.Headers.Authorization = "Bearer the-callers-token";
            using var bearer = new BearerTokenHandler(new CallerToken(context), NullLogger<BearerTokenHandler>.Instance) { InnerHandler = upstream };
            var clients = new StatedJobClients(bearer);

            await EtlForwarder.Forward(
                context, clients, NullLogger.Instance, endpoint.Relay.Method, endpoint.Relay.UpstreamFor(_ => "k1"), FdwReferenceProxyAnswerLog.EtlRelayFailedToProxyRequestTo, TestContext.Current.CancellationToken);

            clients.DefaultAsked.ShouldBe(1, name);
            upstream.Seen.ShouldNotBeNull(name);
            upstream.Seen.Method.Method.ShouldBe(verb.ToString(), name);
            upstream.Seen.Headers.Authorization.ShouldNotBeNull(name);
            upstream.Seen.Headers.Authorization.ToString().ShouldBe("Bearer the-callers-token", name);
        }
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task ARefusalOfTheEtlHostComesBackWithItsStatusContentTypeAndCode()
    {
        const string refusal = "{\"status\":409,\"detail\":\"the key is already held\",\"code\":\"ETL-REFUSED\"}";

        foreach (var (endpoint, verb, _, _, _) in Declared)
        {
            var name = endpoint.GetType().Name;
            var context = Context(verb.ToString());

            var relayed = await EtlForwarder.Forward(
                context, new StatedJobClients(new Handler(_ => Json(HttpStatusCode.Conflict, refusal, "application/problem+json"))), NullLogger.Instance,
                endpoint.Relay.Method, endpoint.Relay.UpstreamFor(_ => "k1"), FdwReferenceProxyAnswerLog.EtlRelayFailedToProxyRequestTo, TestContext.Current.CancellationToken);

            relayed.IsSuccess.ShouldBeTrue(name);
            context.Response.StatusCode.ShouldBe(409, name);
            context.Response.ContentType.ShouldNotBeNull(name);
            context.Response.ContentType.ShouldStartWith("application/problem+json");
            Written(context).ShouldBe(refusal, name);
        }
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task AResumeAsksTheEtlHostForWhatFollowsTheSequenceTheCallerSent()
    {
        var follow = RelayOf<FollowPipelineRunProxyEndpoint>();
        var handler = new Handler(_ => Json(HttpStatusCode.OK, "{\"pieces\":[],\"last\":41}"));
        var context = Context("GET", query: "?after=41&take=50");

        await EtlForwarder.Forward(
            context, new StatedJobClients(handler), NullLogger.Instance, follow.Method, follow.UpstreamFor(_ => "019f8a10-0000-7000-a000-000000000001"), FdwReferenceProxyAnswerLog.EtlRelayFailedToProxyRequestTo, TestContext.Current.CancellationToken);

        handler.Seen.ShouldNotBeNull();
        handler.Seen.RequestUri.ShouldNotBeNull();
        handler.Seen.RequestUri.PathAndQuery.ShouldBe("/api/v1/pipeline-runs/019f8a10-0000-7000-a000-000000000001/stream?after=41&take=50");
        Written(context).ShouldBe("{\"pieces\":[],\"last\":41}");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task ARunReadThatBreaksOffGivesTheCallerNoPartOfItSoTheCallerAsksAgainFromTheSameSequence()
    {
        var follow = RelayOf<FollowPipelineRunProxyEndpoint>();
        var handler = new Handler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BreaksOff("{\"pieces\":[")) });
        var context = Context("GET", query: "?after=41");

        var relayed = await EtlForwarder.Forward(
            context, new StatedJobClients(handler), NullLogger.Instance, follow.Method, follow.UpstreamFor(_ => "019f8a10-0000-7000-a000-000000000001"), FdwReferenceProxyAnswerLog.EtlRelayFailedToProxyRequestTo, TestContext.Current.CancellationToken);

        relayed.IsFailure.ShouldBeTrue();
        relayed.Messages.ShouldHaveSingleItem().Code.ShouldBe(FdwReferenceProxyAnswerLog.EtlRelayFailedToProxyRequestTo(NullLogger.Instance).Code);
        context.Response.HasStarted.ShouldBeFalse();
        Written(context).ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task TheOfferAndTheKeyOfTheRouteAndTheBodyReachTheEtlHostAsTheCallerSentThem()
    {
        var remove = RelayOf<RemovePipelineOfferProxyEndpoint>();
        var removed = new Handler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var removing = Context("DELETE");

        await EtlForwarder.Forward(
            removing, new StatedJobClients(removed), NullLogger.Instance, remove.Method,
            remove.UpstreamFor(name => name == "PipelineId" ? "p1" : "o1"), FdwReferenceProxyAnswerLog.EtlRelayFailedToProxyRequestTo, TestContext.Current.CancellationToken);

        removed.Seen.ShouldNotBeNull();
        removed.Seen.RequestUri.ShouldNotBeNull();
        removed.Seen.RequestUri.PathAndQuery.ShouldBe("/api/v1/pipelines/p1/offers/o1");
        removing.Response.StatusCode.ShouldBe(204);

        var hold = RelayOf<PlacePipelineKeyHoldProxyEndpoint>();
        var held = new Handler(_ => Json(HttpStatusCode.OK, "{}"));
        const string body = "{\"key\":\"chat/9 50%2F\",\"reason\":\"wait\"}";

        await EtlForwarder.Forward(
            Context("POST", body), new StatedJobClients(held), NullLogger.Instance, hold.Method,
            hold.UpstreamFor(_ => null), FdwReferenceProxyAnswerLog.EtlRelayFailedToProxyRequestTo, TestContext.Current.CancellationToken);

        held.Seen.ShouldNotBeNull();
        held.Seen.RequestUri.ShouldNotBeNull();
        held.Seen.RequestUri.PathAndQuery.ShouldBe("/api/v1/pipeline-keys/hold");
        held.SentBody.ShouldBe(body);

        var release = RelayOf<ReleasePipelineKeyHoldProxyEndpoint>();
        var released = new Handler(_ => Json(HttpStatusCode.OK, "{}"));

        await EtlForwarder.Forward(
            Context("DELETE", query: "?key=chat%2F9%2050%252F%26%2B"), new StatedJobClients(released), NullLogger.Instance, release.Method,
            release.UpstreamFor(_ => null), FdwReferenceProxyAnswerLog.EtlRelayFailedToProxyRequestTo, TestContext.Current.CancellationToken);

        released.Seen.ShouldNotBeNull();
        released.Seen.RequestUri.ShouldNotBeNull();
        released.Seen.RequestUri.PathAndQuery.ShouldBe("/api/v1/pipeline-keys/hold?key=chat%2F9%2050%252F%26%2B");
    }
}
