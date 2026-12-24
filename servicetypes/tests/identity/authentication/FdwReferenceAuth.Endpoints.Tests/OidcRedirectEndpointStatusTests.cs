using System.Net;
using System.Net.Http.Json;
using FastEndpoints;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Results;
using Fdw.Services.Authentication.Abstractions.Steps;
using Fdw.Services.Authentication.Steps;
using Fdw.Services.TokenManagers.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using FdwReference.Tests;

namespace FdwReferenceAuth.Endpoints.Tests;

/// <summary>
/// FDW-5774: POST /auth/oidc/redirect answers a failed sign-in start with the status its code's category states, through the
/// real HTTP pipeline. A sign-in from an origin the authority row does not list is refused with AUTHENTICATION-101290 and
/// answers 403, a request with no usable host answers 400, and a row that names no callback source is the host's fault and
/// answers 500; none of them answers the empty redirect it used to. The failures are the real ones FDW's resolver produces
/// (FDW-5730), passed through the runner unwrapped as AuthenticationRunner does.
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class OidcRedirectEndpointStatusTests : IAsyncLifetime
{
    private const string FlowName = "AuthentikLogin";
    private const string ReturnUrl = "https://console.example.test/auth/callback";
    private const string Live = "https://app.example.test";
    private const string Staging = "https://app-staging.preview.example.test";
    private const string ReferenceFlowName = "AuthentikReference";
    private const string ReferencePage = "https://app.example.test/api/v1/scalar/";
    private const string UnknownFlowName = "NoSuchFlow";
    private const string DisabledFlowName = "SwitchedOffFlow";
    private const string BrokenFlowName = "BrokenFlow";
    private const string CallbackPath = "/api/v1/auth/oidc/callback";

    private readonly Mock<IAuthenticationRunner> _runner = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(OidcRedirectEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(OidcRedirectEndpoint);
        });

        var flows = new Mock<IAuthenticationFlowProvider>();
        flows.Setup(f => f.Get(FlowName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<AuthenticationFlow>.Success(new AuthenticationFlow
            {
                Name = FlowName,
                Steps = [],
                RequiredPermissions = [],
                Audience = "reference-api",
                ExecutionLifetime = TimeSpan.FromMinutes(5),
                ReturnUrls = [ReturnUrl],
            }));
        // The API reference page's flow (seed 45): it lists the page itself and no console address.
        flows.Setup(f => f.Get(ReferenceFlowName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<AuthenticationFlow>.Success(new AuthenticationFlow
            {
                Name = ReferenceFlowName,
                Steps = [],
                RequiredPermissions = [],
                Audience = "reference-api",
                ExecutionLifetime = TimeSpan.FromMinutes(5),
                ReturnUrls = [ReferencePage],
            }));
        // The three ways a flow lookup fails, as AuthenticationFlowProvider builds them: coded when the caller named nothing
        // or an operator switched the flow off, a plain failure when the flow is configured and invalid.
        flows.Setup(f => f.Get(UnknownFlowName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<AuthenticationFlow>.Chain(
                AuthenticationResultCodes.ByName("FlowNotFound"),
                GenericResult.Failure(new Fdw.Messages.GenericMessage("No flow named 'NoSuchFlow' is configured"))));
        flows.Setup(f => f.Get(DisabledFlowName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<AuthenticationFlow>.Chain(
                AuthenticationResultCodes.ByName("FlowDisabled"),
                GenericResult.Failure(new Fdw.Messages.GenericMessage("Flow 'SwitchedOffFlow' is switched off"))));
        flows.Setup(f => f.Get(BrokenFlowName, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<AuthenticationFlow>.Failure(new Fdw.Messages.GenericMessage("Flow 'BrokenFlow' failed validation")));
        builder.Services.AddSingleton(flows.Object);
        builder.Services.AddSingleton(_runner.Object);

        _app = builder.Build();
        FastEndpointsTestHost.Serve(_app, routePrefix: null, configurator: null);
        await _app.StartAsync(TestContext.Current.CancellationToken);
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    /// <summary>The authority row a RequestHost host states: the live address kept absolute, both slots' origins listed.</summary>
    private static OidcRedirectStepConfiguration RequestHostAuthority()
    {
        var address = OidcRedirectAddressSources
            .Read("Authentik", "RequestHost", Live + CallbackPath, Live + ", " + Staging, NullLogger.Instance)
            .Value.ShouldNotBeNull();
        return Authority(address.Source, address.RedirectUri, address.AllowedOrigins);
    }

    /// <summary>A row read before its source was stated: no source, the absolute address it always had.</summary>
    private static OidcRedirectStepConfiguration RowWithNoSource()
        => Authority(string.Empty, new Uri(Live + CallbackPath), []);

    private static OidcRedirectStepConfiguration Authority(string source, Uri redirectUri, IReadOnlyList<Uri> origins) => new()
    {
        Name = "Authentik",
        Issuer = "https://login.example.test/application/o/app/",
        AuthorizationEndpoint = new Uri("https://login.example.test/application/o/authorize/"),
        TokenEndpoint = new Uri("https://login.example.test/application/o/token/"),
        JwksUri = new Uri("https://login.example.test/application/o/app/jwks/"),
        ClientId = "client",
        ClientAuthenticationType = "None",
        RedirectUri = redirectUri,
        RedirectAddressSource = source,
        AllowedRedirectOrigins = origins,
        Scopes = ["openid"],
        SubjectClaim = "sub",
        ValidAudiences = ["client"],
        ValidAlgorithms = ["RS256"],
        ClockSkew = TimeSpan.FromSeconds(30),
        AssertableMethods = ["pwd"],
    };

    /// <summary>What FDW's resolver answers for a sign-in request on <paramref name="host"/>, as the step's failed run.</summary>
    private void RunFailsAsTheResolverDoes(OidcRedirectStepConfiguration authority, string? host, string scheme = "https")
    {
        var request = new DefaultHttpContext();
        request.Request.Scheme = scheme;
        if (host is not null)
            request.Request.Host = new HostString(host);
        RunFailsAsTheResolverDoes(authority, request);
    }

    /// <summary>What FDW's resolver answers with <paramref name="request"/> in hand (none when null), as the step's failed run.</summary>
    private void RunFailsAsTheResolverDoes(OidcRedirectStepConfiguration authority, HttpContext? request)
    {
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.SetupGet(a => a.HttpContext).Returns(request);

        var resolved = new HttpOidcRedirectAddressResolver(accessor.Object).Resolve(authority);
        resolved.IsFailure.ShouldBeTrue();
        _runner.Setup(r => r.Run(It.IsAny<AuthenticationFlow>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(resolved.ToNewResult<FlowResult>());
    }

    private Task<HttpResponseMessage> Begin()
        => Begin(FlowName, ReturnUrl);

    private Task<HttpResponseMessage> Begin(string flowName, string returnUrl)
        => _client.PostAsJsonAsync("/auth/oidc/redirect", new { flowName, returnUrl }, TestContext.Current.CancellationToken);

    /// <summary>The refusal's body: a coded error, never the success body with its empty address.</summary>
    private static async Task<string> RefusalBody(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldNotContain("redirectUrl");
        body.ShouldContain("\"code\"");
        return body;
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ASignInFromAnUnlistedOriginIsRefusedWith403AndItsCode()
    {
        RunFailsAsTheResolverDoes(RequestHostAuthority(), "evil.example.com");

        var response = await Begin();

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldContain("AUTHENTICATION-101290");
        body.ShouldNotContain("redirectUrl");
        // The refusal does not tell the caller which origins would have been accepted.
        body.ShouldNotContain("app-staging");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Security")]
    public async Task ASignInRequestWithNoHostIsRefusedWith400()
    {
        RunFailsAsTheResolverDoes(RequestHostAuthority(), host: null);

        var response = await Begin();

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("AUTHENTICATION-21290");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Security")]
    public async Task ASignInRequestWithAnUnusableSchemeIsRefusedWith400()
    {
        RunFailsAsTheResolverDoes(RequestHostAuthority(), "app.example.test", scheme: "ws");

        var response = await Begin();

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("AUTHENTICATION-21291");
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task ASignInWithNoRequestInHandIsTheHostsFaultAnd500WithItsCode()
    {
        RunFailsAsTheResolverDoes(RequestHostAuthority(), request: null);

        var response = await Begin();

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldContain("REDIRECTADDRESS-91290");
        body.ShouldNotContain("redirectUrl");
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task ARowThatNamesNoCallbackSourceIsTheHostsFaultAnd500WithItsCode()
    {
        RunFailsAsTheResolverDoes(RowWithNoSource(), "app.example.test");

        var response = await Begin();

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldContain("AUTHENTICATION-61012");
        body.ShouldNotContain("redirectUrl");
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task ASuspendedRunStillAnswers200WithTheProviderAddress()
    {
        _runner.Setup(r => r.Run(It.IsAny<AuthenticationFlow>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<FlowResult>.Success(
                new FlowResult.Suspended(new Uri("https://login.example.test/application/o/authorize/?client_id=client"), "resume-token")));

        var response = await Begin();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .ShouldContain("https://login.example.test/application/o/authorize/?client_id=client");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AReturnUrlOffTheFlowsListIsRefusedWith403ItsCodeAndTheFlowsName()
    {
        var response = await Begin(FlowName, "https://evil.example.com/auth/callback");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var body = await RefusalBody(response);
        body.ShouldContain("107220");
        body.ShouldContain(FlowName);
        body.ShouldContain("https://evil.example.com/auth/callback");
        // Refused before the provider is contacted: the runner is never reached.
        _runner.Verify(r => r.Run(It.IsAny<AuthenticationFlow>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task TheApiReferenceFlowWithAConsoleReturnUrlIsRefusedWith403ItsCodeAndTheFlowsName()
    {
        var response = await Begin(ReferenceFlowName, ReturnUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var body = await RefusalBody(response);
        body.ShouldContain("107220");
        body.ShouldContain(ReferenceFlowName);
        body.ShouldContain(ReturnUrl);
        _runner.Verify(r => r.Run(It.IsAny<AuthenticationFlow>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task TheApiReferenceFlowWithItsOwnPageIsStarted()
    {
        _runner.Setup(r => r.Run(It.IsAny<AuthenticationFlow>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<FlowResult>.Success(
                new FlowResult.Suspended(new Uri("https://login.example.test/application/o/authorize/?client_id=client"), "resume-token")));

        var response = await Begin(ReferenceFlowName, ReferencePage);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task AFlowNobodyConfiguredIsRefusedWith404AndItsCode()
    {
        var response = await Begin(UnknownFlowName, ReturnUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RefusalBody(response)).ShouldContain("30000");
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task AFlowAnOperatorSwitchedOffIsRefusedWith403AndItsCode()
    {
        var response = await Begin(DisabledFlowName, ReturnUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await RefusalBody(response)).ShouldContain("40000");
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task AFlowConfiguredAndInvalidIsTheHostsFaultAnd500WithAnErrorBody()
    {
        var response = await Begin(BrokenFlowName, ReturnUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        await RefusalBody(response);
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task ARunThatCompletesWithoutRedirectingIsTheHostsFaultAnd500WithItsCodeAndTheFlowsName()
    {
        _runner.Setup(r => r.Run(It.IsAny<AuthenticationFlow>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<FlowResult>.Success(new FlowResult.Completed(new IssuedToken { AccessToken = "token", TokenType = "Bearer", ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5) })));

        var response = await Begin();

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var body = await RefusalBody(response);
        body.ShouldContain("97222");
        body.ShouldContain(FlowName);
    }
}
