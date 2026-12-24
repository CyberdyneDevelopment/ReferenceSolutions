using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FastEndpoints;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Execution;
using Fdw.Services.Authentication.Abstractions.Results;
using Fdw.Services.Authentication.Abstractions.Steps;
using Fdw.Services.Authentication.Sessions;
using Fdw.Services.Users.Results;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FdwReference.Tests;

namespace FdwReferenceAuth.Endpoints.Tests;

/// <summary>
/// FDW-8503, FDW-8575: a sign-in that did not complete answers the platform's coded problem for its failure, through the real HTTP
/// pipeline, and never a sign-in body: a caller whose sign-ins were ended while its credential was issued gets 409, a refused credential 401,
/// nothing presented 400, an issuance fault 500, on both the token exchange and the password login. The callback sends the page back with
/// <c>login_required</c> for the overtaken one, access_denied for a refusal and server_error for an issuance fault. The flow runner is the
/// one stand-in: it answers the failure the framework's runner gives.
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class OvertakenSignInStatusTests : IAsyncLifetime
{
    private const string FlowName = "AuthentikLogin";
    private const string ReturnUrl = "https://console.example.test/auth/callback";

    private const string ResumeCookie = "fdw_oidc_resume";
    private const string ReturnCookie = "fdw_oidc_return";
    private const string FlowCookie = "fdw_oidc_flow";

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
            o.Assemblies = [typeof(TokenExchangeEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(TokenExchangeEndpoint) || t == typeof(PasswordLoginEndpoint) || t == typeof(OidcCallbackEndpoint);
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
        builder.Services.AddSingleton(flows.Object);
        builder.Services.AddSingleton(_runner.Object);
        builder.Services.AddSingleton(new Mock<IAuthorizationCodeStore>(MockBehavior.Strict).Object);
        builder.Services.AddSingleton(new Mock<ISessionCookieDelivery>(MockBehavior.Strict).Object);
        builder.Services.AddSingleton(new Mock<IPresentedPasswordCredentialAccessor>().Object);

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

    // The failure each step gives: the framework's own refusals, and the codes a flow ends with.
    private static IGenericResult<FlowResult> Failed(string? codeName)
    {
        var why = new GenericMessage(MessageSeverity.Information, "Refused the credential presented for 'dana'", "AUTHENTICATION-91241");
        return codeName switch
        {
            null => CredentialRefusals.Refused(why).ToNewResult<FlowResult>(),
            "CredentialNotPresented" => CredentialRefusals.NotPresented(why).ToNewResult<FlowResult>(),
            _ => GenericResult.Chain(AuthenticationResultCodes.ByName(codeName), GenericResult.Failure(why)).ToNewResult<FlowResult>(),
        };
    }

    private void RunnerAnswers(string? codeName)
    {
        _runner.Setup(r => r.Run(It.IsAny<AuthenticationFlow>(), It.IsAny<CancellationToken>())).ReturnsAsync(Failed(codeName));
        _runner.Setup(r => r.Resume(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(Failed(codeName));
    }

    private Task<HttpResponseMessage> TokenExchange()
        => _client.PostAsJsonAsync("/auth/token-exchange", new { flowName = FlowName }, TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> PasswordLogin()
        => _client.PostAsJsonAsync("/auth/login", new { flowName = FlowName, username = "dana", password = "not-the-password" }, TestContext.Current.CancellationToken);

    // The answer is the platform's problem document with the failure's code and its one text, never a sign-in body, and never the cause.
    private static async Task AnsweredWith(HttpResponseMessage response, HttpStatusCode status, string code, string detail)
    {
        response.StatusCode.ShouldBe(status);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldContain("\"code\":\"" + code + "\"");
        body.ShouldContain(detail);
        body.ShouldNotContain("accessToken");
        body.ShouldNotContain("dana");
    }

    // The problem document's own fields: its status is the HTTP status, its title is the one text of the failure's category (never the
    // cause), the instance is the route that was called, and the referenceId is the request's trace id, so the caller can quote it and the
    // operator can find the log lines of that request.
    private static async Task ProblemIs(HttpResponseMessage response, int status, string title, string route)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var root = problem.RootElement;

        root.GetProperty("status").GetInt32().ShouldBe(status);
        root.GetProperty("title").GetString().ShouldBe(title);
        root.GetProperty("instance").GetString().ShouldBe(route);
        root.GetProperty("referenceId").GetString().ShouldNotBeNullOrWhiteSpace();
        root.GetProperty("isRetryable").GetBoolean().ShouldBeFalse();
        root.TryGetProperty("proxyReferenceId", out _).ShouldBeFalse();
    }

    private async Task<string> CallbackError()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/auth/oidc/callback?code=c&state=s");
        request.Headers.Add("Cookie", $"{FlowCookie}={FlowName}; {ReturnCookie}={Uri.EscapeDataString(ReturnUrl)}; {ResumeCookie}=resume-token");
        var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        // The escaped form the page receives: Uri.ToString() would turn %20 back into a space.
        return response.Headers.Location!.OriginalString;
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task AnOvertakenSignInAnswers409OnBothRoutes()
    {
        RunnerAnswers("SignInOvertaken");

        await AnsweredWith(await TokenExchange(), HttpStatusCode.Conflict, "AUTHENTICATION-41005", "Your access changed while you were signing in. Sign in again.");
        await AnsweredWith(await PasswordLogin(), HttpStatusCode.Conflict, "AUTHENTICATION-41005", "Your access changed while you were signing in. Sign in again.");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ARefusedCredentialAnswers401WithOneTextOnBothRoutes()
    {
        RunnerAnswers(null);

        await AnsweredWith(await TokenExchange(), HttpStatusCode.Unauthorized, "AUTHENTICATION-50003", "The credential was not accepted");
        await AnsweredWith(await PasswordLogin(), HttpStatusCode.Unauthorized, "AUTHENTICATION-50003", "The credential was not accepted");
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task ACredentialNotPresentedAnswers400OnBothRoutes()
    {
        RunnerAnswers("CredentialNotPresented");

        await AnsweredWith(await TokenExchange(), HttpStatusCode.BadRequest, "AUTHENTICATION-20002", "A credential is required to sign in");
        await AnsweredWith(await PasswordLogin(), HttpStatusCode.BadRequest, "AUTHENTICATION-20002", "A credential is required to sign in");
    }

    // FDW-8575 (DR-12685): beside the status, the code and the text, the problem document says its own status, its category's title, the
    // route and a referenceId on both routes, whatever the cause was.
    [Theory]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    [InlineData("SignInOvertaken", 409, "The request conflicted with the current state of the resource")]
    [InlineData(null, 401, "Authentication failed or is required")]
    [InlineData("CredentialNotPresented", 400, "The request was invalid")]
    [InlineData("IssuanceFailed", 500, "An unexpected error occurred")]
    public async Task AFailedSignInAnswersTheProblemDocumentOfItsCategoryOnBothRoutes(string? codeName, int status, string title)
    {
        RunnerAnswers(codeName);

        await ProblemIs(await TokenExchange(), status, title, "/auth/token-exchange");
        await ProblemIs(await PasswordLogin(), status, title, "/auth/login");
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task AnIssuanceFaultAnswers500OnBothRoutes()
    {
        RunnerAnswers("IssuanceFailed");

        (await TokenExchange()).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await PasswordLogin()).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
    }

    // FDW-8575: its change reads every refusal through the mapper and its code, and the one answer it leaves as it was is the password that was
    // proved and must be changed: 403 with the flag and no token, the body of the sign-in answer and not a problem document, so the caller sends
    // the user to change it instead of reading it as a wrong password (FDW-825).
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task APasswordThatMustBeChangedStillAnswers403WithTheFlagAndNoTokenOnPasswordLogin()
    {
        _runner.Setup(r => r.Run(It.IsAny<AuthenticationFlow>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult.Failure(UserResultCodes.ByName("PasswordChangeRequired")).ToNewResult<FlowResult>());

        var response = await PasswordLogin();

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("passwordChangeRequired").GetBoolean().ShouldBeTrue();
        body.RootElement.GetProperty("accessToken").GetString().ShouldBeEmpty();
        body.RootElement.TryGetProperty("code", out _).ShouldBeFalse();
        body.RootElement.TryGetProperty("referenceId", out _).ShouldBeFalse();
    }

    [Theory]
    [Trait("Priority", "P1")]
    [InlineData("SignInOvertaken", "login_required", "Your+access+changed")]
    [InlineData(null, "access_denied", "could+not+be+completed")]
    [InlineData("IssuanceFailed", "server_error", "could+not+create")]
    public async Task TheCallbackSendsThePageBackWithTheErrorOfTheFailure(string? codeName, string error, string text)
    {
        RunnerAnswers(codeName);

        var location = await CallbackError();

        location.ShouldContain("error=" + error);
        location.Replace("%20", "+", StringComparison.Ordinal).ShouldContain(text);
    }
}
