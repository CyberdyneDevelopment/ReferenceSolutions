using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading;
using FastEndpoints;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Notifications.Configuration;
using Fdw.Services.Settings;
using FdwReferenceNotifications.Endpoints;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using FdwReference.Tests;

namespace FdwReferenceMessaging.Endpoints.Tests;

/// <summary>FDW-10803: a new notification rule is not refused because the description of another rule cannot be read.</summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class CreateNotificationRuleRouteTests : IAsyncLifetime
{
    private const string Route = "/api/v1/notifications/rules";

    // Strict: a read of the rules with their descriptions fails the test.
    private readonly Mock<INotificationRuleConfigurationProvider> _rules = new(MockBehavior.Strict);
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
        builder.Services.AddAuthorization(o => o.AddPolicy("notifications/rules:write", p => p.RequireClaim("perm", "notifications/rules:write")));
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(CreateNotificationRuleEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(CreateNotificationRuleEndpoint);
        });

        _rules
            .Setup(p => p.Get(ConfigurationLevels.RecordOnly, ConfigurationReadOptions.WithoutFilledMembers, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<INotificationRuleImplementationConfiguration>>.Success(
                [new NotificationRuleImplementationConfiguration { Id = Guid.NewGuid(), Name = "Existing" }]));
        _rules
            .Setup(p => p.Save(
                It.IsAny<NotificationRuleImplementationConfiguration>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult.Success());
        builder.Services.AddSingleton(_rules.Object);
        builder.Services.AddSingleton(new Lazy<IEffectiveSettingsProvider>(() => Mock.Of<IEffectiveSettingsProvider>()));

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
    public async Task ANewRuleIsMadeWithoutReadingTheDescriptionsOfTheOthers()
    {
        var response = await Create("New");

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await Body(response));
        Saved(Times.Once());
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task ANameARuleAlreadyHasIsAConflict()
    {
        var response = await Create("Existing");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, await Body(response));
        Saved(Times.Never());
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task RulesThatCannotBeReadRefuseTheNewOne()
    {
        _rules
            .Setup(p => p.Get(ConfigurationLevels.RecordOnly, ConfigurationReadOptions.WithoutFilledMembers, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<INotificationRuleImplementationConfiguration>>.Failure(new GenericMessage("the store does not answer")));

        var response = await Create("New");

        response.IsSuccessStatusCode.ShouldBeFalse(await Body(response));
        Saved(Times.Never());
    }

    private void Saved(Times times) => _rules.Verify(
        p => p.Save(
            It.IsAny<NotificationRuleImplementationConfiguration>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
        times);

    private async Task<HttpResponseMessage> Create(string name)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Route, UriKind.Relative))
        {
            Content = JsonContent.Create(new
            {
                name,
                isEnabled = false,
                conditionOperator = "And",
                notificationServiceType = "Console",
                notificationServiceName = "DevConsole",
                severity = "Info",
            }),
        };
        request.Headers.Add(HeaderScheme.Header, "notifications/rules:write");
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<string> Body(HttpResponseMessage response)
        => await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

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
