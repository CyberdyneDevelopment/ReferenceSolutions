using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading;
using FastEndpoints;
using Fdw.Operations;
using Fdw.Operations.Configuration;
using Fdw.Operations.Evaluations.ScheduleFails;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Authorization.Authorization;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Settings;
using FdwReferenceEvaluations.Endpoints;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using FdwReference.Tests;

namespace FdwReferenceOperations.Endpoints.Tests;

/// <summary>
/// FDW-7205: an evaluation's description is kept in the descriptions table, not in a column, and the evaluation list still returns it. (No escalation route answers a policy's
/// description, so none is tested for it.)
/// </summary>
/// <remarks>
/// The real endpoint, routed as the host routes it, over a stand-in for the evaluation provider that answers what the provider answers once it has filled the description from
/// the descriptions table (<c>EvaluationDescriptionsTests</c> covers the fill itself).
/// </remarks>
public sealed class EvaluationDescriptionRouteTests : IAsyncLifetime
{
    private const string Text = "Pauses a schedule when three of its fires in a row failed";

    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication(HeaderScheme.Name)
            .AddScheme<AuthenticationSchemeOptions, HeaderScheme>(HeaderScheme.Name, _ => { });

        // A route's policy states a permission, or several of which any one is enough, so the host resolves it with the policy provider and handler a real host
        // registers. The caller holds the permissions its perm claims state.
        var authorization = new Mock<IFrameworkAuthorizationService>();
        authorization
            .Setup(a => a.Authorize(It.IsAny<IAuthenticationContext>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IAuthenticationContext caller, string resource, string action, CancellationToken _) =>
                GenericResult<bool>.Success(caller.Permissions.Contains($"{resource}:{action}", StringComparer.Ordinal)));
        builder.Services.AddSingleton(authorization.Object);
        builder.Services.AddSingleton(Mock.Of<ISystemRoleConfiguration>());
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, FdwAuthorizationPolicyProvider>();
        builder.Services.AddSingleton<IAuthorizationHandler, FrameworkPermissionHandler>();
        builder.Services.AddAuthorization();

        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(ListEvaluationsEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(ListEvaluationsEndpoint);
        });

        var evaluations = new Mock<IEvaluationConfigurationProvider>();
        evaluations
            .Setup(p => p.Get(It.IsAny<DomainQuery>(), It.IsAny<int>(), It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ConfigurationPage<IEvaluationImplementationConfiguration>>.Success(
                PageOf<IEvaluationImplementationConfiguration>(
                    new ServerScheduleFailsEvaluationConfiguration
                    {
                        Id = Guid.NewGuid(), Name = "ScheduleFailureLimit", Domain = "Evaluation", Implementation = "ServerScheduleFails", IsEnabled = true, FiresOnEntry = true,
                        Description = Text,
                    })));
        builder.Services.AddSingleton(evaluations.Object);

        // The page routes size their page from the paging settings (PaginationQuery.Resolve answers 500 without a settings provider), so the host declares them as a real server does.
        var settings = new Mock<IEffectiveSettingsProvider>();
        settings.Setup(s => s.Read<int>(SettingDefinitions.DefaultPaginationSize, It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<StatedSetting<int>>.Success(StatedSetting<int>.Of(50)));
        settings.Setup(s => s.Read<int>(SettingDefinitions.MaxPaginationSize, It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<StatedSetting<int>>.Success(StatedSetting<int>.Of(1000)));
        builder.Services.AddSingleton(settings.Object);

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        FastEndpointsTestHost.Serve(_app, routePrefix: "api/v1", configurator: null);
        await _app.StartAsync(TestContext.Current.CancellationToken);
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task TheEvaluationListStillReturnsEachEvaluationsDescription()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/v1/evaluations", UriKind.Relative));
        request.Headers.Add(HeaderScheme.Header, "evaluations:read");

        var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        body.ShouldContain(Text);
    }

    // One page holding the records given, as the provider answers a page once it has filled the description.
    private static ConfigurationPage<T> PageOf<T>(params T[] records)
        => new(0, 50, false, _ => Stream(records));

    private static async IAsyncEnumerable<T> Stream<T>(IEnumerable<T> records)
    {
        await Task.CompletedTask.ConfigureAwait(false);
        foreach (var record in records)
            yield return record;
    }

    /// <summary>Authenticates a caller carrying the permissions named in one header; no header, no identity.</summary>
    private sealed class HeaderScheme(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "Test";
        public const string Header = "X-Test-Permissions";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(Header, out var permissions))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity(
                permissions.ToString().Split(',').Select(p => new Claim("perm", p.Trim())), Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Name)));
        }
    }
}
