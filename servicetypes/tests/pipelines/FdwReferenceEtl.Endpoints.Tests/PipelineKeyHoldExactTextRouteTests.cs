using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using FastEndpoints;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Etl.Execution.Claims;
using FdwReferencePipelines.Endpoints;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using FdwReference.Tests;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// FDW-8052: the hold routes act on exactly the key the caller sends, whatever characters it holds: the body of <c>POST /pipeline-keys/hold</c> and the query value of <c>DELETE /pipeline-keys/hold?key=</c>.
/// The old routes that carried the key in the path are gone.
/// </summary>
/// <remarks>The real endpoints, routed as the host routes them; the hold service and the caller's identity are the only stand-ins.</remarks>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class PipelineKeyHoldExactTextRouteTests : IAsyncLifetime
{
    private static readonly Guid Tenant = Guid.Parse("22222222-0000-0000-0000-000000000002");
    private static readonly Guid Person = Guid.Parse("55555555-0000-0000-0000-000000000005");

    private readonly Mock<IPipelineKeyHolds> _holds = new(MockBehavior.Strict);
    private WebApplication _app = null!;

    public static TheoryData<string> Keys => ["chat/9", ".", "..", "50%2F9", "a b", "a&b+c?d=e#f"];

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthentication(SignedIn.Name).AddScheme<AuthenticationSchemeOptions, SignedIn>(SignedIn.Name, _ => { });
        builder.Services.AddAuthorization(o => o.AddPolicy("pipelines:hold", policy => policy.RequireAuthenticatedUser()));
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(PlacePipelineKeyHoldEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(PlacePipelineKeyHoldEndpoint) || t == typeof(ReleasePipelineKeyHoldEndpoint);
        });

        var caller = Mock.Of<IAuthenticationContext>(c => c.IsAuthenticated && c.UserId == Person.ToString("D") && c.ActiveTenantId == Tenant);
        builder.Services.AddSingleton(Mock.Of<IAuthenticationContextAccessor>(a => a.Current == caller));
        builder.Services.AddSingleton(_holds.Object);

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        FastEndpointsTestHost.Serve(_app, routePrefix: "api/v1", configurator: null);
        await _app.StartAsync(TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    [MemberData(nameof(Keys))]
    public async Task APlacedHoldIsOnExactlyTheKeyTheBodyStates(string key)
    {
        _holds.Setup(h => h.Place(Tenant, key, Person, "a reason", It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<PipelineKeyHold>.Success(new PipelineKeyHold(Person, DateTimeOffset.Parse("2026-11-26T12:00:00+00:00"), "a reason")));

        var status = await Send("POST", QueryString.Empty, JsonSerializer.Serialize(new { key, reason = "a reason" }));

        status.ShouldBe(StatusCodes.Status200OK);
        _holds.VerifyAll();
    }

    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    [MemberData(nameof(Keys))]
    public async Task AReleaseIsOfExactlyTheKeyTheQueryStates(string key)
    {
        _holds.Setup(h => h.Release(Tenant, key, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<PipelineKeyHoldReleased>.Success(new PipelineKeyHoldReleased(Person, [])));

        var status = await Send("DELETE", new QueryString("?key=" + Uri.EscapeDataString(key)), body: null);

        status.ShouldBe(StatusCodes.Status200OK);
        _holds.VerifyAll();
    }

    private async Task<int> Send(string method, QueryString query, string? body)
    {
        var answered = await _app.GetTestServer().SendAsync(
            context =>
            {
                context.Request.Method = method;
                context.Request.Path = new PathString("/api/v1/pipeline-keys/hold");
                context.Request.QueryString = query;
                if (body is null)
                    return;

                var bytes = Encoding.UTF8.GetBytes(body);
                context.Request.ContentType = "application/json";
                context.Request.ContentLength = bytes.Length;
                context.Request.Body = new MemoryStream(bytes);
            },
            TestContext.Current.CancellationToken);
        return answered.Response.StatusCode;
    }

    /// <summary>Every call is signed in; the person and tenant come from the authentication context the endpoints read.</summary>
    private sealed class SignedIn(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "Test";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            => Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "caller")], Name)), Name)));
    }
}
