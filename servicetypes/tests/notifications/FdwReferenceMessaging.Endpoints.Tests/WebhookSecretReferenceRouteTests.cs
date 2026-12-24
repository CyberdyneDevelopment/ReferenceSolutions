using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using FastEndpoints;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Outbound;
using Fdw.Services.Results;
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
/// FDW-9223: a webhook notification service's secret reference is reserved to the platform administrator, on the create route and on the update route.
/// </summary>
/// <remarks>
/// The real endpoints, routed as the host routes them; the notification provider and the definition of a platform administrator are the stand-ins.
/// "Nothing is sent" is read as "nothing is saved": a service that was not saved is never called.
/// </remarks>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class WebhookSecretReferenceRouteTests : IAsyncLifetime
{
    private static readonly Guid AdministratorId = Guid.Parse("aaaaaaaa-1111-4222-8333-444444444444");
    private static readonly Guid StoredAdministratorId = Guid.Parse("bbbbbbbb-1111-4222-8333-444444444444");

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
            o.Assemblies = [typeof(CreateWebhookNotificationEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(CreateWebhookNotificationEndpoint) || t == typeof(UpdateWebhookNotificationEndpoint);
        });

        var roles = new Mock<ISystemRoleConfiguration>();
        roles.Setup(r => r.IsPlatformAdmin(It.IsAny<ClaimsPrincipal>())).Returns((ClaimsPrincipal user) => user.HasClaim("admin", "true"));
        builder.Services.AddSingleton(roles.Object);

        // The platform administrator's list allows hooks.example.com and nothing else.
        var addresses = new Mock<IOutboundAddressPolicy>();
        addresses
            .Setup(p => p.Check(It.IsAny<Uri>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Uri address, CancellationToken _) => address.Host == "hooks.example.com"
                ? GenericResult.Success()
                : GenericResult.Failure(
                    ServicesResultCodes.ByName("OutboundAddressNotAllowed"),
                    ResultDetails.Create("address", address.ToString(), "setting", "AllowedOutboundAddresses")));
        builder.Services.AddSingleton(addresses.Object);

        _provider
            .Setup(p => p.Get(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<INotificationImplementationConfiguration>.Success(default!));
        _provider
            .Setup(p => p.Get("Stored", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => GenericResult<INotificationImplementationConfiguration>.Success(Stored()));
        _provider
            .Setup(p => p.Save(It.IsAny<WebhookNotificationConfiguration>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((WebhookNotificationConfiguration saved, string _, string _, string _, CancellationToken _) => _saved.Add(saved))
            .ReturnsAsync(GenericResult.Success());
        _provider
            .Setup(p => p.Update(It.IsAny<WebhookNotificationConfiguration>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((WebhookNotificationConfiguration saved, string _, string _, string _, CancellationToken _) => _saved.Add(saved))
            .ReturnsAsync(GenericResult.Success());
        builder.Services.AddSingleton(_provider.Object);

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
    public async Task ANotificationServiceCreatedByARoleThatIsNotAPlatformAdministratorCannotStateWhichSecretItSends()
    {
        var response = await Send(HttpMethod.Post, "/api/v1/notifications/webhook", Service("Hook", "Main", "partner-hook"), administrator: false);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await Body(response));
        _saved.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ANotificationServiceCreatedWithAnAddressTheAdministratorDoesNotAllowIsNotSaved()
    {
        var response = await Send(HttpMethod.Post, "/api/v1/notifications/webhook", Service("Hook", "Main", "partner-hook", "https://attacker.example.net/collect"), administrator: true);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await Body(response));
        _saved.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ANotificationServiceChangedToAnAddressTheAdministratorDoesNotAllowIsNotSaved()
    {
        var response = await Send(HttpMethod.Patch, "/api/v1/notifications/webhook/Stored", Service("Stored", "Main", "partner-hook", "https://attacker.example.net/collect"), administrator: true);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await Body(response));
        _saved.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ANotificationServiceCreatedByARoleThatIsNotAPlatformAdministratorWithNoSecretIsSaved()
    {
        var response = await Send(HttpMethod.Post, "/api/v1/notifications/webhook", Service("Hook", null, null), administrator: false);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await Body(response));
        var saved = _saved.ShouldHaveSingleItem();
        saved.SecretManagerName.ShouldBeNull();
        saved.SecretReferenceStatedBy.ShouldBeNull();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ANotificationServiceCreatedByAPlatformAdministratorKeepsTheSecretItStatesAndRecordsWhoStatedIt()
    {
        var response = await Send(HttpMethod.Post, "/api/v1/notifications/webhook", Service("Hook", "Main", "partner-hook"), administrator: true);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await Body(response));
        var saved = _saved.ShouldHaveSingleItem();
        saved.SecretManagerName.ShouldBe("Main");
        saved.SecretKeyName.ShouldBe("partner-hook");
        saved.SecretReferenceStatedBy.ShouldBe(AdministratorId);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ANotificationServiceChangedByARoleThatIsNotAPlatformAdministratorCannotChangeWhichSecretItSends()
    {
        var response = await Send(HttpMethod.Patch, "/api/v1/notifications/webhook/Stored", Service("Stored", "Other", "other-key"), administrator: false);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await Body(response));
        _saved.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ANotificationServiceChangedByARoleThatIsNotAPlatformAdministratorKeepsTheSecretAnAdministratorStated()
    {
        var response = await Send(HttpMethod.Patch, "/api/v1/notifications/webhook/Stored", Service("Stored", "Main", "partner-hook"), administrator: false);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await Body(response));
        var saved = _saved.ShouldHaveSingleItem();
        saved.SecretManagerName.ShouldBe("Main");
        saved.SecretReferenceStatedBy.ShouldBe(StoredAdministratorId);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ANotificationServiceChangedByAPlatformAdministratorRecordsTheAdministratorWhoStatedTheNewSecret()
    {
        var response = await Send(HttpMethod.Patch, "/api/v1/notifications/webhook/Stored", Service("Stored", "Other", "other-key"), administrator: true);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await Body(response));
        var saved = _saved.ShouldHaveSingleItem();
        saved.SecretManagerName.ShouldBe("Other");
        saved.SecretKeyName.ShouldBe("other-key");
        saved.SecretReferenceStatedBy.ShouldBe(AdministratorId);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ANotificationServiceWhoseSecretIsClearedByARoleThatIsNotAPlatformAdministratorKeepsNoSecretAndNoRecordOfWhoStatedIt()
    {
        var response = await Send(HttpMethod.Patch, "/api/v1/notifications/webhook/Stored", Service("Stored", null, null), administrator: false);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await Body(response));
        var saved = _saved.ShouldHaveSingleItem();
        saved.SecretManagerName.ShouldBeNull();
        saved.SecretReferenceStatedBy.ShouldBeNull();
    }

    private static WebhookNotificationConfiguration Stored() => new()
    {
        Id = Guid.Parse("11111111-aaaa-4bbb-8ccc-222222222222"),
        Name = "Stored",
        IsEnabled = true,
        Url = "https://hooks.example.com/notify",
        Method = "POST",
        ContentType = "application/json",
        RetryCount = 0,
        TimeoutSeconds = 30,
        SecretManagerName = "Main",
        SecretKeyName = "partner-hook",
        SecretReferenceStatedBy = StoredAdministratorId,
    };

    private static object Service(string name, string? manager, string? key, string url = "https://hooks.example.com/notify") => new
    {
        name,
        isEnabled = true,
        url,
        method = "POST",
        contentType = "application/json",
        retryCount = 0,
        timeoutSeconds = 30,
        secretManagerName = manager,
        secretKeyName = key,
    };

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, object body, bool administrator)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative)) { Content = JsonContent.Create(body) };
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
