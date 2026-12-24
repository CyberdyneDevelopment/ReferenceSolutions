using System.Net;
using System.Net.Http.Json;
using FastEndpoints;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Execution;
using Fdw.Services.Authentication.Abstractions.Results;
using Fdw.Services.Authentication.Abstractions.Steps;
using Fdw.Services.Authentication.Sessions;
using Fdw.Services.TokenManagers.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FdwReference.Tests;

namespace FdwReferenceAuth.Endpoints.Tests;

/// <summary>
/// FDW-6945: every sign-in route that selects a flow answers a flow that cannot be run with the lookup's own coded failure
/// (the platform's ProblemDetails) and FlowSelectionStatus's one rule (FDW-910), never an empty success body: a flow nobody
/// configured 404, a flow an operator switched off 403 (its own code's category is Conflict, the rule answers 403), a flow
/// configured and invalid 500. The redirect start was converted in FDW-6941 (OidcRedirectEndpointStatusTests); this covers
/// password login, token exchange, redeem and the callback, through the real HTTP pipeline. The runner, the session
/// delivery and the credential accessor are strict: a refused selection never reaches them.
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class FlowSelectionRefusalTests : IAsyncLifetime
{
    private const string FlowName = "AuthentikLogin";
    private const string ReturnUrl = "https://console.example.test/auth/callback";
    private const string UnknownFlowName = "NoSuchFlow";
    private const string DisabledFlowName = "SwitchedOffFlow";
    private const string BrokenFlowName = "BrokenFlow";

    // The callback's cookies, as OidcRedirectEndpoint sets them.
    private const string ResumeCookie = "fdw_oidc_resume";
    private const string ReturnCookie = "fdw_oidc_return";
    private const string FlowCookie = "fdw_oidc_flow";

    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(PasswordLoginEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(PasswordLoginEndpoint)
                || t == typeof(TokenExchangeEndpoint)
                || t == typeof(RedeemEndpoint)
                || t == typeof(OidcCallbackEndpoint);
        });

        var flows = new Mock<IAuthenticationFlowProvider>(MockBehavior.Strict);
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
        // The three ways a flow lookup fails, as AuthenticationFlowProvider builds them (as in OidcRedirectEndpointStatusTests).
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

        // Redeem reads the flow from the code it redeems: one code per flow name.
        var codes = new Mock<IAuthorizationCodeStore>(MockBehavior.Strict);
        foreach (var name in new[] { UnknownFlowName, DisabledFlowName, BrokenFlowName })
        {
            codes.Setup(c => c.Redeem(CodeFor(name), It.IsAny<CancellationToken>()))
                .ReturnsAsync(GenericResult<RedeemedCode>.Success(new RedeemedCode
                {
                    FlowName = name,
                    Token = new IssuedToken { AccessToken = "never-sent", TokenType = "Bearer", ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5) },
                }));
        }

        builder.Services.AddSingleton(codes.Object);
        builder.Services.AddSingleton(new Mock<IAuthenticationRunner>(MockBehavior.Strict).Object);
        builder.Services.AddSingleton(new Mock<ISessionCookieDelivery>(MockBehavior.Strict).Object);
        builder.Services.AddSingleton(new Mock<IPresentedPasswordCredentialAccessor>(MockBehavior.Strict).Object);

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

    private static string CodeFor(string flowName) => "code-for-" + flowName;

    private Task<HttpResponseMessage> PasswordLogin(string? flowName)
        => _client.PostAsJsonAsync("/auth/login", new { flowName, username = "someone", password = "not-checked" }, TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> TokenExchange(string flowName)
        => _client.PostAsJsonAsync("/auth/token-exchange", new { flowName }, TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> Redeem(string flowName)
        => _client.PostAsJsonAsync("/auth/redeem", new { authCode = CodeFor(flowName) }, TestContext.Current.CancellationToken);

    private async Task<HttpResponseMessage> Callback(string flowName, string returnUrl)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/auth/oidc/callback?code=c&state=s");
        request.Headers.Add("Cookie", $"{FlowCookie}={flowName}; {ReturnCookie}={Uri.EscapeDataString(returnUrl)}; {ResumeCookie}=resume-token");
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>The refusal's body: a coded error with the expected code, never the success body.</summary>
    private static async Task RefusedWith(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldContain("\"code\"");
        body.ShouldContain(code);
        body.ShouldNotContain("accessToken");
        body.ShouldNotContain("tokenType");
        body.ShouldNotContain("never-sent");
    }

    // ── Password login ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("Priority", "P1")]
    public async Task PasswordLoginRefusesAnUnknownFlowWith404AndItsCode()
        => await RefusedWith(await PasswordLogin(UnknownFlowName), HttpStatusCode.NotFound, "30000");

    [Fact]
    [Trait("Priority", "P1")]
    public async Task PasswordLoginRefusesASwitchedOffFlowWith403AndItsCode()
        => await RefusedWith(await PasswordLogin(DisabledFlowName), HttpStatusCode.Forbidden, "40000");

    [Fact]
    [Trait("Priority", "P1")]
    public async Task PasswordLoginAnswersAnInvalidFlowAsTheHostsFault500()
    {
        var response = await PasswordLogin(BrokenFlowName);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain("accessToken");
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task PasswordLoginThatNamesNoFlowIsRefusedWith400AndItsCode()
        => await RefusedWith(await PasswordLogin(null), HttpStatusCode.BadRequest, "27226");

    // ── Token exchange ──────────────────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("Priority", "P1")]
    public async Task TokenExchangeRefusesAnUnknownFlowWith404AndItsCode()
        => await RefusedWith(await TokenExchange(UnknownFlowName), HttpStatusCode.NotFound, "30000");

    [Fact]
    [Trait("Priority", "P1")]
    public async Task TokenExchangeRefusesASwitchedOffFlowWith403AndItsCodeNot404()
        => await RefusedWith(await TokenExchange(DisabledFlowName), HttpStatusCode.Forbidden, "40000");

    [Fact]
    [Trait("Priority", "P1")]
    public async Task TokenExchangeAnswersAnInvalidFlowAsTheHostsFault500Not404()
    {
        var response = await TokenExchange(BrokenFlowName);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain("accessToken");
    }

    // ── Redeem ──────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("Priority", "P1")]
    public async Task RedeemOfACodeWhoseFlowIsGoneIsRefusedWith404AndItsCode()
        => await RefusedWith(await Redeem(UnknownFlowName), HttpStatusCode.NotFound, "30000");

    [Fact]
    [Trait("Priority", "P1")]
    public async Task RedeemOfACodeWhoseFlowWasSwitchedOffIsRefusedWith403AndItsCode()
        => await RefusedWith(await Redeem(DisabledFlowName), HttpStatusCode.Forbidden, "40000");

    [Fact]
    [Trait("Priority", "P1")]
    public async Task RedeemOfACodeWhoseFlowIsInvalidIsTheHostsFault500AndSendsNoToken()
    {
        var response = await Redeem(BrokenFlowName);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain("never-sent");
    }

    // ── Callback ────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    [Trait("Priority", "P1")]
    public async Task CallbackRefusesAnUnknownFlowWith404AndItsCode()
        => await RefusedWith(await Callback(UnknownFlowName, ReturnUrl), HttpStatusCode.NotFound, "30000");

    [Fact]
    [Trait("Priority", "P1")]
    public async Task CallbackRefusesASwitchedOffFlowWith403AndItsCode()
        => await RefusedWith(await Callback(DisabledFlowName, ReturnUrl), HttpStatusCode.Forbidden, "40000");

    [Fact]
    [Trait("Priority", "P1")]
    public async Task CallbackAnswersAnInvalidFlowAsTheHostsFault500()
    {
        var response = await Callback(BrokenFlowName, ReturnUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain("accessToken");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task CallbackRefusesAReturnUrlTheFlowNoLongerAllowsWith403AndTheStartsCode()
        => await RefusedWith(await Callback(FlowName, "https://elsewhere.example.test/auth/callback"), HttpStatusCode.Forbidden, "107220");
}
