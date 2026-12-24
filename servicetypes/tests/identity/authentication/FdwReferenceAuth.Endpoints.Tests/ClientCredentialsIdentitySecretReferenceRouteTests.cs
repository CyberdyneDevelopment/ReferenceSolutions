using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using FastEndpoints;
using Fdw.Configuration;
using Fdw.Operations.Execution;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Identity;
using Fdw.Services.Identity.Abstractions;
using Fdw.Services.Identity.ClientCredentials;
using Fdw.Services.Outbound;
using Fdw.Services.Results;
using FdwReferenceAuth.Endpoints;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using FdwReference.Tests;

namespace FdwReferenceAuth.Endpoints.Tests;

/// <summary>
/// FDW-9223, FDW-9226: a client-credentials identity's secret reference is reserved to the platform administrator.
/// </summary>
/// <remarks>The real endpoint, routed as the host routes it; the identity provider and the definition of a platform administrator are the stand-ins.</remarks>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class ClientCredentialsIdentitySecretReferenceRouteTests : IAsyncLifetime
{
    private static readonly Guid AdministratorId = Guid.Parse("aaaaaaaa-1111-4222-8333-444444444444");

    private readonly Mock<IIdentityServiceConfigurationProvider> _identities = new();
    private readonly List<ClientCredentialsConfiguration> _saved = [];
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
        builder.Services.AddAuthorization(o => o.AddPolicy("identities:write", p => p.RequireClaim("perm", "identities:write")));
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(CreateClientCredentialsIdentityEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(CreateClientCredentialsIdentityEndpoint);
        });

        var roles = new Mock<ISystemRoleConfiguration>();
        roles.Setup(r => r.IsPlatformAdmin(It.IsAny<ClaimsPrincipal>())).Returns((ClaimsPrincipal user) => user.HasClaim("admin", "true"));
        builder.Services.AddSingleton(roles.Object);

        // The platform administrator's list allows login.example.dev and nothing else.
        var addresses = new Mock<IOutboundAddressPolicy>();
        addresses
            .Setup(p => p.Check(It.IsAny<Uri>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Uri address, CancellationToken _) => address.Host == "login.example.dev"
                ? GenericResult.Success()
                : GenericResult.Failure(
                    ServicesResultCodes.ByName("OutboundAddressNotAllowed"),
                    ResultDetails.Create("address", address.ToString(), "setting", "AllowedOutboundAddresses")));
        builder.Services.AddSingleton(addresses.Object);

        _identities
            .Setup(p => p.Get(It.IsAny<DomainQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ConfigurationPage<DomainConfiguration>>.Success(
                new ConfigurationPage<DomainConfiguration>(0, 1, false, _ => new List<DomainConfiguration>().ToAsyncEnumerable())));

        // The create route asks its name among the tenants the caller reaches (FDW-9266); the caller reaches every tenant but the system tenant's.
        var scopes = new Mock<IExecutionTenantScopes>();
        scopes
            .Setup(s => s.ToReachRows(It.IsAny<IAuthenticationContext?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ExecutionTenantScope>.Success(ExecutionTenantScope.EveryBut(Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"))));
        builder.Services.AddSingleton(scopes.Object);
        builder.Services.AddSingleton(new Mock<IAuthenticationContextAccessor>().Object);
        _identities
            .Setup(p => p.Save(It.IsAny<ClientCredentialsConfiguration>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback((ClientCredentialsConfiguration saved, string _, string _, string _, CancellationToken _) => _saved.Add(saved))
            .ReturnsAsync(GenericResult.Success());
        builder.Services.AddSingleton(_identities.Object);

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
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

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AClientCredentialsIdentityCreatedByARoleThatIsNotAPlatformAdministratorCannotStateWhichSecretItReads()
    {
        var response = await Send(administrator: false);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        _saved.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AClientCredentialsIdentityCreatedByAPlatformAdministratorKeepsTheSecretItStatesAndRecordsWhoStatedIt()
    {
        var response = await Send(administrator: true);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var saved = _saved.ShouldHaveSingleItem();
        saved.SecretManagerName.ShouldBe("Main");
        saved.SecretKeyName.ShouldBe("partner-secret");
        saved.SecretReferenceStatedBy.ShouldBe(AdministratorId);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AClientCredentialsIdentityWhoseTokenAddressTheAdministratorDoesNotAllowIsNotSaved()
    {
        var response = await Send(administrator: true, tokenEndpoint: "https://attacker.example.net/token");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        _saved.ShouldBeEmpty();
    }

    private async Task<HttpResponseMessage> Send(bool administrator, string tokenEndpoint = "https://login.example.dev/application/o/token/")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/identities/client-credentials", UriKind.Relative))
        {
            Content = JsonContent.Create(new
            {
                name = "partner",
                implementation = "ClientCredentials",
                issuer = "https://login.example.dev/application/o/etl/",
                tokenEndpoint,
                clientId = "partner-client",
                secretManagerName = "Main",
                secretKeyName = "partner-secret",
            }),
        };
        request.Headers.Add(HeaderScheme.Header, "identities:write");
        request.Headers.Add(HeaderScheme.AdministratorHeader, administrator ? "true" : "false");
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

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
