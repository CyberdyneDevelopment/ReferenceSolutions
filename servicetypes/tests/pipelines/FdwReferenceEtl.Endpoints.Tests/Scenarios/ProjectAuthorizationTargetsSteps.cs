using System.Net.Http.Json;
using FastEndpoints;
using Fdw.Claims.Abstractions;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Etl.Projects.Abstractions;
using Fdw.Services.Etl.Projects.Abstractions.Configuration;
using Fdw.Services.Etl.Projects.Writers;
using Fdw.Web.RestEndpoints.Security;
using FdwReferenceEtl.Endpoints.Nodes;
using FdwReferenceProjects.Endpoints;
using FluentValidation;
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

namespace FdwReferenceEtl.Endpoints.Tests.Scenarios;

/// <summary>
/// The steps of ProjectAuthorizationTargets.feature (FDW-9798): a host that serves RST's real GET, PATCH and DELETE project endpoints, its FastEndpoints
/// configured with RST's own <see cref="ReferenceEndpoints.AttachEndpointChecks"/> over <see cref="ReferenceEndpoints.OrderedEndpointChecks"/>, so FDW's real
/// permission and authorization-target checks run, and the target of each request is resolved by RST's real <see cref="OrchestrationNodeAuthorizationTargetKind"/>.
/// The project store (a stand-in <see cref="IOrchestrationNodeConfigurationProvider"/>) and the sign-in (<see cref="CredentialHeaderScheme"/>) are the
/// test's own.
/// </summary>
[Binding]
internal sealed class ProjectAuthorizationTargetsSteps : IAsyncDisposable
{
    private static readonly Type[] Served = [typeof(GetProjectEndpoint), typeof(UpdateProjectEndpoint), typeof(DeleteProjectEndpoint)];

    private readonly Dictionary<string, Guid> _tenants = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _projectIds = new(StringComparer.Ordinal);
    private readonly HashSet<Guid> _deleted = [];
    private readonly Mock<IOrchestrationNodeConfigurationProvider> _projects = new();
    private WebApplication? _app;
    private HttpResponseMessage? _response;
    private string _body = string.Empty;

    [Given("a host serving the ETL project routes with the checks RST attaches")]
    public async Task Hosted()
    {
        // The kind the project requests name, and each request's declarations, are what the host's registration check accepts.
        ReferenceEquals(AuthorizationTargetKinds.ByName("orchestration_node"), AuthorizationTargetKinds.NotFound)
            .ShouldBeFalse("RST's orchestration_node kind is not among FDW's AuthorizationTargetKinds");
        foreach (var endpoint in Served)
        {
            var declared = AuthorizationTargets.CheckEndpoint(endpoint, NullLogger.Instance);
            declared.IsSuccess.ShouldBeTrue(declared.CurrentMessage);
        }

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication(CredentialHeaderScheme.Name)
            .AddScheme<AuthenticationSchemeOptions, CredentialHeaderScheme>(CredentialHeaderScheme.Name, _ => { });
        // The policies admit any signed-in caller: the permission itself is FDW's permission check's to answer, the first of the checks RST attaches.
        builder.Services.AddAuthorization(o =>
        {
            o.AddPolicy("projects:read", p => p.RequireAuthenticatedUser());
            o.AddPolicy("projects:write", p => p.RequireAuthenticatedUser());
        });
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(GetProjectEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => Served.Contains(t);
        });
        builder.Services.AddSingleton(_projects.Object);
        // The update endpoint is built with a writer; no scenario lets an update through, so its validator is never asked.
        builder.Services.AddSingleton(new OrchestrationNodeConfigurationWriter(
            _projects.Object, new Mock<IValidator<OrchestrationNodeImplementationConfiguration>>(MockBehavior.Strict).Object));

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        var checks = ReferenceEndpoints.OrderedEndpointChecks(NullLogger.Instance);
        checks.IsSuccess.ShouldBeTrue(checks.CurrentMessage);
        FastEndpointsTestHost.Serve(_app, routePrefix: null, configurator: ReferenceEndpoints.AttachEndpointChecks(checks.Value.ShouldNotBeNull()));
        await _app.StartAsync(TestContext.Current.CancellationToken);
    }

    [Given("the project {string} is held by the tenant {string}")]
    public void HeldBy(string project, string tenant) => Stored(project, Tenant(tenant));

    [Given("the project {string} states no tenant")]
    public void StatesNoTenant(string project) => Stored(project, tenantId: null);

    [Given("the project {string} is not found")]
    public void NotFound(string project)
        => _projects
            .Setup(p => p.Get(Project(project), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IOrchestrationNodeImplementationConfiguration>.Failure(new GenericMessage($"no project has the id of '{project}'")));

    [When("an API key holding {string} with a tenant detail for {string} calls {word} on the project {string}")]
    public Task KeyWithADetail(string permission, string reached, string method, string project)
        => Call(CredentialKinds.ApiKey.Name, permission, Tenant(reached), method, project);

    [When("an API key holding {string} with no authorization details calls {word} on the project {string}")]
    public Task KeyWithNoDetails(string permission, string method, string project)
        => Call(CredentialKinds.ApiKey.Name, permission, reached: null, method, project);

    [When("a signed-in person holding {string} with a tenant detail for {string} calls {word} on the project {string}")]
    public Task PersonWithADetail(string permission, string reached, string method, string project)
        => Call(CredentialKinds.Session.Name, permission, Tenant(reached), method, project);

    [When("a signed-in person holding {string} with no authorization details calls {word} on the project {string}")]
    public Task PersonWithNoDetails(string permission, string method, string project)
        => Call(CredentialKinds.Session.Name, permission, reached: null, method, project);

    [Then("the host answers {int}")]
    public void Answers(int status) => ((int)_response.ShouldNotBeNull().StatusCode).ShouldBe(status, _body);

    [Then("the refusal states the tenant {string}")]
    public void TheRefusalStatesTheTenant(string tenant) => _body.ShouldContain(Tenant(tenant).ToString("D"), customMessage: _body);

    [Then("the refusal says the token carries no authorization_details")]
    public void TheRefusalSaysNoDetails() => _body.ShouldContain("carries no authorization_details", customMessage: _body);

    [Then("the refusal says the project {string} could not be resolved")]
    public void TheRefusalSaysTheProjectCouldNotBeResolved(string project)
    {
        _body.ShouldContain(Project(project).ToString("D"), customMessage: _body);
        _body.ShouldContain("could not be resolved", customMessage: _body);
    }

    [Then("the project {string} was deleted")]
    public void WasDeleted(string project) => _deleted.ShouldContain(Project(project), _body);

    [Then("the project {string} was not deleted")]
    public void WasNotDeleted(string project) => _deleted.ShouldNotContain(Project(project), _body);

    public async ValueTask DisposeAsync()
    {
        _response?.Dispose();
        if (_app is null)
            return;

        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    // A project the store reads by its id, held by the tenant given or by none, and that the store deletes when asked.
    private void Stored(string project, Guid? tenantId)
    {
        var id = Project(project);
        var node = new OrchestrationNodeImplementationConfiguration { Id = id, Name = project, TenantId = tenantId, IsEnabled = true };
        _projects
            .Setup(p => p.Get(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IOrchestrationNodeImplementationConfiguration>.Success(node));
        _projects
            .Setup(p => p.Delete(id, It.IsAny<CancellationToken>()))
            .Callback(() => _deleted.Add(id))
            .ReturnsAsync(GenericResult.Success());
    }

    private async Task Call(string credential, string permission, Guid? reached, string method, string project)
    {
        using var client = _app.ShouldNotBeNull().GetTestClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri($"/projects/{Project(project):D}", UriKind.Relative));
        request.Headers.Add(CredentialHeaderScheme.CredentialHeader, credential);
        request.Headers.Add(CredentialHeaderScheme.PermissionsHeader, permission);
        if (reached is { } tenant)
            request.Headers.Add(CredentialHeaderScheme.TenantsHeader, tenant.ToString("D"));

        // A PATCH carries a body, as a client's update does; the other routes take none.
        if (string.Equals(method, HttpMethod.Patch.Method, StringComparison.OrdinalIgnoreCase))
            request.Content = JsonContent.Create(new { description = "moved" });

        _response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        _body = await _response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private Guid Tenant(string name) => _tenants.TryGetValue(name, out var known) ? known : _tenants[name] = Guid.CreateVersion7();

    private Guid Project(string name) => _projectIds.TryGetValue(name, out var known) ? known : _projectIds[name] = Guid.CreateVersion7();
}
