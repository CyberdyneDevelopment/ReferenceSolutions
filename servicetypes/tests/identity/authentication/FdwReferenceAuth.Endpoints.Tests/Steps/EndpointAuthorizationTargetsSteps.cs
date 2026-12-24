using FastEndpoints;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;
using ReferenceEndpoints = FdwReferenceEndpoints.Endpoints;
using FdwReference.Tests;

namespace FdwReferenceAuth.Endpoints.Tests.Steps;

/// <summary>
/// The steps of EndpointAuthorizationTargets.feature (FDW-9651, FDW-9707): a host whose FastEndpoints are configured with RST's own
/// <see cref="ReferenceEndpoints.AttachEndpointChecks"/> over <see cref="ReferenceEndpoints.OrderedEndpointChecks"/>, so FDW's real permission and
/// authorization-target checks, and the host's own <see cref="HostEndpointCheck"/>, run in the order RST attaches them. Only the route, the
/// authentication scheme and the host check are the test's own.
/// </summary>
[Binding]
internal sealed class EndpointAuthorizationTargetsSteps : IAsyncDisposable
{
    private readonly Dictionary<string, Guid> _tenants = new(StringComparer.Ordinal);
    private WebApplication? _app;
    private HttpResponseMessage? _response;
    private string _body = string.Empty;

    [Given("a host whose endpoints carry the checks RST attaches, serving a route whose request declares its tenant as a target")]
    public async Task Hosted()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication(DetailsHeaderScheme.Name)
            .AddScheme<AuthenticationSchemeOptions, DetailsHeaderScheme>(DetailsHeaderScheme.Name, _ => { });
        // The policy admits any signed-in caller: the permission itself is FDW's permission check's to answer, the first of the checks RST attaches.
        builder.Services.AddAuthorization(o => o.AddPolicy("tenants:read", p => p.RequireAuthenticatedUser()));
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(TenantTargetEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(TenantTargetEndpoint);
        });

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        var checks = ReferenceEndpoints.OrderedEndpointChecks(NullLogger.Instance);
        checks.IsSuccess.ShouldBeTrue(checks.CurrentMessage);
        FastEndpointsTestHost.Serve(_app, routePrefix: null, configurator: ReferenceEndpoints.AttachEndpointChecks(checks.Value.ShouldNotBeNull()));
        await _app.StartAsync(TestContext.Current.CancellationToken);
    }

    [When("a caller holding {string} with a tenant detail for {string} asks for the tenant {string}")]
    public Task AskedWithADetail(string permission, string reached, string asked)
        => Ask(permission, Tenant(reached).ToString(), asked);

    [When("a caller holding {string} with no authorization details asks for the tenant {string}")]
    public Task AskedWithNoDetails(string permission, string asked) => Ask(permission, null, asked);

    [Then("the host answers {int}")]
    public void Answers(int status) => ((int)_response.ShouldNotBeNull().StatusCode).ShouldBe(status, _body);

    [Then("the refusal states the tenant {string}")]
    public void TheRefusalStatesTheTenant(string tenant) => _body.ShouldContain(Tenant(tenant).ToString(), customMessage: _body);

    [Then("the host's own check ran after FDW's checks")]
    public void TheHostCheckRan()
        => _response.ShouldNotBeNull().Headers.TryGetValues(HostCheckPreProcessor.Header, out _).ShouldBeTrue(_body);

    [Then("the host's own check did not run before FDW's checks refused the call")]
    public void TheHostCheckDidNotRunFirst()
        => _response.ShouldNotBeNull().Headers.Contains(HostCheckPreProcessor.Header).ShouldBeFalse(_body);

    public async ValueTask DisposeAsync()
    {
        _response?.Dispose();
        if (_app is null)
            return;

        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private async Task Ask(string permission, string? reached, string asked)
    {
        using var client = _app.ShouldNotBeNull().GetTestClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Get, new Uri(TenantTargetEndpoint.Route.Replace("{TenantId}", Tenant(asked).ToString(), StringComparison.Ordinal), UriKind.Relative));
        request.Headers.Add(DetailsHeaderScheme.PermissionsHeader, permission);
        if (reached is not null)
            request.Headers.Add(DetailsHeaderScheme.TenantsHeader, reached);

        _response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        _body = await _response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private Guid Tenant(string name) => _tenants.TryGetValue(name, out var known) ? known : _tenants[name] = Guid.CreateVersion7();
}
