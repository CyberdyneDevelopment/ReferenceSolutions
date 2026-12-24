using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading;
using FastEndpoints;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Notifications.Abstractions;
using Fdw.Services.Notifications.Configuration;
using Fdw.Services.Notifications.Endpoints;
using Fdw.Services.Settings;
using Fdw.Web.RestEndpoints.Query;
using FdwReferenceNotifications.Endpoints;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using FdwReference.Tests;

namespace FdwReferenceMessaging.Endpoints.Tests;

/// <summary>
/// FDW-7203: a notification's, a notification rule's and a notification list's description is kept in the descriptions table, not in a column, and every route that returned
/// it still returns it: the notifications list, the notification rules list, the notification lists route and the notification rules query.
/// </summary>
/// <remarks>
/// The real endpoints, routed as the host routes them, over stand-ins for the providers that answer what the providers answer once they have filled the description from
/// the descriptions table (<c>NotificationDescriptionsTests</c> and <c>NotificationRuleDescriptionsTests</c> cover the fill itself).
/// </remarks>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class NotificationDescriptionRouteTests : IAsyncLifetime
{
    private const string NotificationText = "Where a dev failure is announced";
    private const string RuleText = "Tells the on-call list when a run fails";
    private const string ListText = "The people paged out of hours";

    private readonly Mock<IDomainRecordProvider<NotificationDomainConfiguration>> _notifications = new();
    private readonly Mock<INotificationRuleConfigurationProvider> _rules = new();
    private readonly Mock<INotificationLists> _lists = new();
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
        builder.Services.AddAuthorization(o =>
        {
            o.AddPolicy("notifications:read", p => p.RequireClaim("perm", "notifications:read"));
            o.AddPolicy("notifications/rules:read", p => p.RequireClaim("perm", "notifications/rules:read"));
            o.AddPolicy("notifications/lists:read", p => p.RequireClaim("perm", "notifications/lists:read"));
        });
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(ListNotificationsEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(ListNotificationsEndpoint) || t == typeof(ListNotificationRulesEndpoint) || t == typeof(ListNotificationListsEndpoint);
        });

        _notifications
            .Setup(p => p.Get(It.IsAny<DomainQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ConfigurationPage<NotificationDomainConfiguration>>.Success(
                PageOf(new NotificationDomainConfiguration { Id = Guid.NewGuid(), Name = "DevConsole", Implementation = "Console", IsEnabled = true, Description = NotificationText })));
        _rules
            .Setup(p => p.Get(It.IsAny<DomainQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ConfigurationPage<NotificationRuleDomainConfiguration>>.Success(
                PageOf(new NotificationRuleDomainConfiguration { Id = Guid.NewGuid(), Name = "FailedRuns", IsEnabled = true, Severity = "Error", Description = RuleText })));
        _lists
            .Setup(l => l.List(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<DomainSearch?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<NotificationListSummaryDto>>.Success(
                [new NotificationListSummaryDto { Id = Guid.NewGuid(), Name = "on-call", IsEnabled = true, Description = ListText }]));
        builder.Services.AddSingleton(_notifications.Object);
        builder.Services.AddSingleton(_rules.Object);
        builder.Services.AddSingleton(_lists.Object);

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
    public async Task TheNotificationsListStillReturnsEachNotificationsDescription()
    {
        var response = await Get("/api/v1/notifications", "notifications:read");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await Body(response));
        (await Body(response)).ShouldContain(NotificationText);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task TheNotificationRulesListStillReturnsEachRulesDescription()
    {
        var response = await Get("/api/v1/notifications/rules", "notifications/rules:read");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await Body(response));
        (await Body(response)).ShouldContain(RuleText);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public async Task TheNotificationListsRouteStillReturnsEachListsDescription()
    {
        var response = await Get("/api/v1/notifications/lists", "notifications/lists:read");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await Body(response));
        (await Body(response)).ShouldContain(ListText);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public void TheRulesQueryAnswersTheDescriptionAsAFilledFieldThatCanBeFilteredOn()
    {
        var fields = new DeclaredFields(_rules.Object, NullLogger<QueryNotificationRulesEndpoint>.Instance).Declared;

        var description = fields.Single(field => string.Equals(field.Name, "description", StringComparison.Ordinal));

        // FDW-8148: a filter on the description is answered over the descriptions table in the same query; a sort on it stays refused.
        description.IsFilled.ShouldBeTrue();
        description.IsDescription.ShouldBeTrue();
        description.IsFilterable.ShouldBeTrue();
        description.Read.ShouldNotBeNull().Invoke(new NotificationRuleDomainConfiguration { Description = RuleText }).ShouldBe(RuleText);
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

    private async Task<HttpResponseMessage> Get(string path, string permission)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.Add(HeaderScheme.Header, permission);
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<string> Body(HttpResponseMessage response)
        => await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    /// <summary>The rules query endpoint, with the fields it declares made readable.</summary>
    private sealed class DeclaredFields(INotificationRuleConfigurationProvider provider, ILogger<QueryNotificationRulesEndpoint> logger)
        : QueryNotificationRulesEndpoint(provider, logger)
    {
        public IReadOnlyList<QueryableField> Declared => QueryableFields;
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
