using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using FastEndpoints;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Settings;
using FdwReferenceNotifications.Endpoints;
using FdwReferenceNotifications.Webhook;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using FdwReference.Tests;

namespace FdwReferenceMessaging.Endpoints.Tests;

/// <summary>
/// FDW-9223: the generic notification create takes a secret manager and key only from a platform administrator, whatever type of notification it makes.
/// </summary>
/// <remarks>
/// The real endpoint, routed as the host routes it, making a Webhook notification (the type this test project registers). The notification provider,
/// the settings provider and the definition of a platform administrator are the stand-ins.
/// </remarks>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class GenericNotificationSecretReferenceRouteTests : IAsyncLifetime
{
    private static readonly Guid AdministratorId = Guid.Parse("aaaaaaaa-1111-4222-8333-444444444444");

    private readonly Mock<INotificationConfigurationProvider> _provider = new();
    private readonly List<WebhookNotificationConfiguration> _saved = [];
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
        builder.Services.AddAuthorization(o => o.AddPolicy("notifications:write", p => p.RequireClaim("perm", "notifications:write")));
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(CreateNotificationEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(CreateNotificationEndpoint);
        });

        var roles = new Mock<ISystemRoleConfiguration>();
        roles.Setup(r => r.IsPlatformAdmin(It.IsAny<ClaimsPrincipal>())).Returns((ClaimsPrincipal user) => user.HasClaim("admin", "true"));
        builder.Services.AddSingleton(roles.Object);

        // The webhook address is on the platform administrator's list; the address check has its own tests.
        builder.Services.AddSingleton<global::Fdw.Services.Outbound.IOutboundAddressPolicy, AllowEveryAddress>();

        _provider
            .Setup(p => p.Get(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<INotificationImplementationConfiguration>.Success(default!));
        _provider
            .Setup(p => p.Save(It.IsAny<INotificationImplementationConfiguration>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((INotificationImplementationConfiguration saved, string _, string _, string _, CancellationToken _) => _saved.Add((WebhookNotificationConfiguration)saved))
            .ReturnsAsync(GenericResult.Success());
        builder.Services.AddSingleton(_provider.Object);

        // The create route asks the platform administrator's list of allowed addresses before it saves a channel; these tests state a webhook address and every address is allowed (FDW-9245).
        builder.Services.AddSingleton<global::Fdw.Services.Outbound.IOutboundAddressPolicy, AllowEveryAddress>();

        // The request states every setting it sends, so nothing is read through the settings provider.
        builder.Services.AddSingleton(new Lazy<IEffectiveSettingsProvider>(() => new Mock<IEffectiveSettingsProvider> { DefaultValueProvider = global::Fdw.Tests.UnstatedSettingsProvider.Instance }.Object));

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
    [Trait("Category", "Security")]
    public async Task ANotificationCreatedByARoleThatIsNotAPlatformAdministratorCannotStateWhichSecretItReads()
    {
        var response = await Send("Hook", "Main", "partner-hook", administrator: false);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await Body(response));
        _saved.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ANotificationCreatedByAPlatformAdministratorKeepsTheSecretItStatesAndRecordsWhoStatedIt()
    {
        var response = await Send("Hook", "Main", "partner-hook", administrator: true);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await Body(response));
        var saved = _saved.ShouldHaveSingleItem();
        saved.SecretManagerName.ShouldBe("Main");
        saved.SecretKeyName.ShouldBe("partner-hook");
        saved.SecretReferenceStatedBy.ShouldBe(AdministratorId);
    }

    private async Task<HttpResponseMessage> Send(string name, string? manager, string? key, bool administrator)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/api/v1/notifications", UriKind.Relative))
        {
            Content = JsonContent.Create(new
            {
                name,
                notificationType = "Webhook",
                isEnabled = true,
                secretManagerName = manager,
                secretKeyName = key,
                settings = new
                {
                    Url = "https://hooks.example.com/notify",
                    Method = "POST",
                    ContentType = "application/json",
                    RetryCount = 0,
                    TimeoutSeconds = 30,
                },
            }),
        };
        request.Headers.Add(HeaderScheme.Header, "notifications:write");
        request.Headers.Add(HeaderScheme.AdministratorHeader, administrator ? "true" : "false");
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<string> Body(HttpResponseMessage response)
        => await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    /// <summary>Authenticates a caller carrying the permissions named in one header, who is a platform administrator when the other header says so.</summary>
    private sealed class HeaderScheme(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "Test";
        public const string Header = "X-Test-Permissions";
        public const string AdministratorHeader = "X-Test-Administrator";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(Header, out var permissions))
                return Task.FromResult(AuthenticateResult.NoResult());

            var administrator = Request.Headers.TryGetValue(AdministratorHeader, out var flag) && flag == "true";
            var claims = permissions.ToString().Split(',').Select(p => new Claim("perm", p.Trim())).ToList();
            claims.Add(new Claim("sub", administrator ? AdministratorId.ToString() : Guid.Parse("cccccccc-1111-4222-8333-444444444444").ToString()));
            if (administrator)
                claims.Add(new Claim("admin", "true"));

            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Name)), Name)));
        }
    }
}
