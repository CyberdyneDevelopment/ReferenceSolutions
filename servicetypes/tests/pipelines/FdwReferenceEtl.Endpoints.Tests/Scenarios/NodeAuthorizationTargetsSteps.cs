using System.Net.Http.Json;
using FastEndpoints;
using Fdw.Claims.Abstractions;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Etl.Projects.Abstractions;
using Fdw.Services.Etl.Projects.Abstractions.Configuration;
using Fdw.Services.Etl.Projects.Writers;
using Fdw.Services.Pipelines.Abstractions;
using Fdw.Web.RestEndpoints.Security;
using FdwReferenceEtl.Endpoints.Nodes;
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
/// The steps of NodeAuthorizationTargets.feature (FDW-9808): a host that serves RST's real GET, PATCH, DELETE and POST node endpoints, its
/// FastEndpoints configured with RST's own <see cref="ReferenceEndpoints.AttachEndpointChecks"/> over <see cref="ReferenceEndpoints.OrderedEndpointChecks"/>,
/// so FDW's real permission and authorization-target checks run, and the target of each request is resolved by RST's real
/// <see cref="OrchestrationNodeAuthorizationTargetKind"/>. The node store (a stand-in <see cref="IOrchestrationNodeConfigurationProvider"/>) and the
/// sign-in (<see cref="CredentialHeaderScheme"/>) are the test's own, as in ProjectAuthorizationTargetsSteps. The step texts name the node routes, so
/// they never match a step of the project feature.
/// </summary>
[Binding]
internal sealed class NodeAuthorizationTargetsSteps : IAsyncDisposable
{
    private static readonly Type[] Served =
    [
        typeof(GetOrchestrationNodeEndpoint), typeof(UpdateOrchestrationNodeEndpoint), typeof(DeleteOrchestrationNodeEndpoint),
        typeof(CreateOrchestrationNodeEndpoint),
    ];

    // The provider's members that change what is stored: none may be called on a refused call.
    private static readonly string[] Writes = ["Save", "Update", "Delete"];

    private readonly Dictionary<string, Guid> _tenants = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _nodeIds = new(StringComparer.Ordinal);
    private readonly HashSet<Guid> _deleted = [];
    private readonly Mock<IOrchestrationNodeConfigurationProvider> _nodes = new();
    private WebApplication? _app;
    private HttpResponseMessage? _response;
    private string _body = string.Empty;

    [Given("a host serving the ETL node routes with the checks RST attaches")]
    public async Task Hosted()
    {
        // The kind the node requests name, and each request's declarations, are what the host's registration check accepts.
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
            o.Assemblies = [typeof(GetOrchestrationNodeEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => Served.Contains(t);
        });
        builder.Services.AddSingleton(_nodes.Object);
        // The update and create endpoints are built with a writer and the pipeline provider; no scenario lets an update or a create through, so
        // neither the validator nor the pipeline provider is ever asked, and both refuse anything they are asked.
        builder.Services.AddSingleton(new Mock<IPipelineConfigurationProvider>(MockBehavior.Strict).Object);
        builder.Services.AddSingleton(new OrchestrationNodeConfigurationWriter(
            _nodes.Object, new Mock<IValidator<OrchestrationNodeImplementationConfiguration>>(MockBehavior.Strict).Object));

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        var checks = ReferenceEndpoints.OrderedEndpointChecks(NullLogger.Instance);
        checks.IsSuccess.ShouldBeTrue(checks.CurrentMessage);
        FastEndpointsTestHost.Serve(_app, routePrefix: null, configurator: ReferenceEndpoints.AttachEndpointChecks(checks.Value.ShouldNotBeNull()));
        await _app.StartAsync(TestContext.Current.CancellationToken);
    }

    [Given("the node {string} is held by the tenant {string}")]
    public void HeldBy(string node, string tenant)
    {
        var id = Node(node);
        _nodes
            .Setup(p => p.Get(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IOrchestrationNodeImplementationConfiguration>.Success(
                new OrchestrationNodeImplementationConfiguration { Id = id, Name = node, TenantId = Tenant(tenant), IsEnabled = true }));
        _nodes
            .Setup(p => p.Delete(id, It.IsAny<CancellationToken>()))
            .Callback(() => _deleted.Add(id))
            .ReturnsAsync(GenericResult.Success());
    }

    [Given("the node {string} is not found")]
    public void NotFound(string node)
        => _nodes
            .Setup(p => p.Get(Node(node), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IOrchestrationNodeImplementationConfiguration>.Failure(new GenericMessage($"no node has the id of '{node}'")));

    [When("an API key holding {string} with a tenant detail for {string} calls {word} on the node {string}")]
    public Task KeyWithADetail(string permission, string reached, string method, string node)
        => Call(CredentialKinds.ApiKey.Name, permission, Tenant(reached), method, node);

    [When("an API key holding {string} with no authorization details calls {word} on the node {string}")]
    public Task KeyWithNoDetails(string permission, string method, string node)
        => Call(CredentialKinds.ApiKey.Name, permission, reached: null, method, node);

    [When("a signed-in person holding {string} with no authorization details calls {word} on the node {string}")]
    public Task PersonWithNoDetails(string permission, string method, string node)
        => Call(CredentialKinds.Session.Name, permission, reached: null, method, node);

    [When("an API key holding {string} with a tenant detail for {string} creates a node under {string}")]
    public async Task KeyCreatesUnder(string permission, string reached, string parent)
    {
        using var client = _app.ShouldNotBeNull().GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/nodes", UriKind.Relative));
        Signed(request, CredentialKinds.ApiKey.Name, permission, Tenant(reached));
        request.Content = JsonContent.Create(new { name = "child", nodeType = "Step", parentId = Node(parent), isEnabled = true });
        await Send(client, request);
    }

    [Then("the node route answers {int}")]
    public void Answers(int status) => ((int)_response.ShouldNotBeNull().StatusCode).ShouldBe(status, _body);

    [Then("the node route's refusal states the tenant {string}")]
    public void TheRefusalStatesTheTenant(string tenant) => _body.ShouldContain(Tenant(tenant).ToString("D"), customMessage: _body);

    [Then("the node route's refusal says the token carries no authorization_details")]
    public void TheRefusalSaysNoDetails() => _body.ShouldContain("carries no authorization_details", customMessage: _body);

    [Then("the node route's refusal says the node {string} could not be resolved")]
    public void TheRefusalSaysTheNodeCouldNotBeResolved(string node)
    {
        _body.ShouldContain(Node(node).ToString("D"), customMessage: _body);
        _body.ShouldContain("could not be resolved", customMessage: _body);
    }

    [Then("the node {string} was deleted")]
    public void WasDeleted(string node) => _deleted.ShouldContain(Node(node), _body);

    [Then("no node was written")]
    public void NothingWritten()
    {
        _deleted.ShouldBeEmpty(_body);
        _nodes.Invocations.ShouldNotContain(i => Writes.Contains(i.Method.Name, StringComparer.Ordinal), _body);
    }

    public async ValueTask DisposeAsync()
    {
        _response?.Dispose();
        if (_app is null)
            return;

        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private async Task Call(string credential, string permission, Guid? reached, string method, string node)
    {
        using var client = _app.ShouldNotBeNull().GetTestClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri($"/nodes/{Node(node):D}", UriKind.Relative));
        Signed(request, credential, permission, reached);

        // A PATCH carries a body, as a client's update does; the other routes take none.
        if (string.Equals(method, HttpMethod.Patch.Method, StringComparison.OrdinalIgnoreCase))
            request.Content = JsonContent.Create(new { description = "moved" });

        await Send(client, request);
    }

    private static void Signed(HttpRequestMessage request, string credential, string permission, Guid? reached)
    {
        request.Headers.Add(CredentialHeaderScheme.CredentialHeader, credential);
        request.Headers.Add(CredentialHeaderScheme.PermissionsHeader, permission);
        if (reached is { } tenant)
            request.Headers.Add(CredentialHeaderScheme.TenantsHeader, tenant.ToString("D"));
    }

    private async Task Send(HttpClient client, HttpRequestMessage request)
    {
        _response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        _body = await _response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private Guid Tenant(string name) => _tenants.TryGetValue(name, out var known) ? known : _tenants[name] = Guid.CreateVersion7();

    private Guid Node(string name) => _nodeIds.TryGetValue(name, out var known) ? known : _nodeIds[name] = Guid.CreateVersion7();
}
