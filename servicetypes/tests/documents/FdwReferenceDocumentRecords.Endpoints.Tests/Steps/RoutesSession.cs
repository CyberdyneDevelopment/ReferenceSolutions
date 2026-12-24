using System.Text;
using FastEndpoints;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Endpoints;
using Fdw.Services.Authentication.Abstractions.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FdwReference.Tests;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>
/// The host a scenario's routes are served by, the people who may call them and the last answer, held once for a scenario so the step classes of every feature
/// of this project (the routes over a store double, the routes over a real connection) read the same answer. Reqnroll gives each step class of a scenario this one instance.
/// </summary>
public sealed class RoutesSession : IDisposable
{
    private const string Read = "organizations:read";
    private const string Write = "organizations:write";

    private readonly CallerAccessor _caller = new();
    private readonly Dictionary<string, (Guid Id, string[] Permissions)> _people = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _requirements = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _documents = new(StringComparer.Ordinal);
    private WebApplication? _app;
    private Guid _organizationId;

    /// <summary>Gets the status of the last answer.</summary>
    public int Status => (int)(Response ?? throw new InvalidOperationException("no request was sent in this scenario")).StatusCode;

    /// <summary>Gets the body of the last answer.</summary>
    public string Body { get; private set; } = string.Empty;

    private HttpResponseMessage? Response { get; set; }

    /// <summary>Gets the Id of a person who is signed in the scenario.</summary>
    /// <param name="user">The person's name.</param>
    /// <returns>The Id the host knows them by.</returns>
    public Guid IdOf(string user) => _people[user].Id;

    /// <summary>States a person who may read and write and one who may only read.</summary>
    /// <param name="writer">Who may read and write.</param>
    /// <param name="reader">Who may only read.</param>
    public void AddPeople(string writer, string reader)
    {
        _people[writer] = (Guid.CreateVersion7(), [Read, Write]);
        _people[reader] = (Guid.CreateVersion7(), [Read]);
    }

    /// <summary>Gets the Id a scenario's requirement of this name is held under, making one the first time it is asked.</summary>
    /// <param name="name">The requirement's name.</param>
    /// <returns>Its Id.</returns>
    public Guid RequirementId(string name) => _requirements.TryGetValue(name, out var found) ? found : _requirements[name] = Guid.CreateVersion7();

    /// <summary>Gets the Id a scenario's document of this name is held under, making one the first time it is asked.</summary>
    /// <param name="name">The document's name.</param>
    /// <returns>Its Id.</returns>
    public Guid DocumentId(string name) => _documents.TryGetValue(name, out var found) ? found : _documents[name] = Guid.CreateVersion7();

    /// <summary>Starts a host that serves the document record routes of the real closures, finding each organization's store through the given finder.</summary>
    /// <param name="stores">Finds an organization's store.</param>
    /// <param name="organizationId">The organization the scenario's calls are about.</param>
    /// <returns>A task that ends when the host has started.</returns>
    public async Task Start(IDocumentRecordStores stores, Guid organizationId)
    {
        _organizationId = organizationId;
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication(HeaderScheme.Name)
            .AddScheme<AuthenticationSchemeOptions, HeaderScheme>(HeaderScheme.Name, _ => { });
        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy(Read, policy => policy.RequireClaim(HeaderScheme.PermissionClaim, Read));
            options.AddPolicy(Write, policy => policy.RequireClaim(HeaderScheme.PermissionClaim, Write));
        });
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(ListDocumentDefinitionsEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = type => type.Assembly == typeof(ListDocumentDefinitionsEndpoint).Assembly && type.Name.EndsWith("Endpoint", StringComparison.Ordinal);
        });
        builder.Services.AddSingleton(stores);
        builder.Services.AddSingleton<IAuthenticationContextAccessor>(_caller);

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        FastEndpointsTestHost.Serve(_app, routePrefix: "api/v1", configurator: null);
        await _app.StartAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Sends one request to a route of the organization and keeps the answer.</summary>
    /// <param name="user">Who sends it; null for nobody signed in.</param>
    /// <param name="method">The verb.</param>
    /// <param name="route">The route below the organization's document-records, with its query.</param>
    /// <param name="json">The body, or null for none.</param>
    /// <returns>A task that ends when the answer is read.</returns>
    public Task Send(string? user, HttpMethod method, string route, string? json) => SendTo(_organizationId, user, method, route, json);

    /// <summary>Sends one request to a route of the given organization, which is not the one the scenario is about, and keeps the answer.</summary>
    /// <param name="organizationId">The organization the route is of.</param>
    /// <param name="user">Who sends it; null for nobody signed in.</param>
    /// <param name="method">The verb.</param>
    /// <param name="route">The route below the organization's document-records, with its query.</param>
    /// <param name="json">The body, or null for none.</param>
    /// <returns>A task that ends when the answer is read.</returns>
    public async Task SendTo(Guid organizationId, string? user, HttpMethod method, string route, string? json)
    {
        _caller.Current = user is null ? null : Context(user);
        using var client = (_app ?? throw new InvalidOperationException("no host was started in this scenario")).GetTestClient();
        using var request = new HttpRequestMessage(method, new Uri($"/api/v1/organizations/{organizationId:D}/document-records/{route}", UriKind.Relative));
        if (user is not null)
        {
            request.Headers.Add(HeaderScheme.UserHeader, user);
            request.Headers.Add(HeaderScheme.PermissionsHeader, string.Join(',', _people[user].Permissions));
        }

        if (!string.IsNullOrEmpty(json))
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        Response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        Body = await Response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Stops the host and drops the last answer.</summary>
    public void Dispose()
    {
        Response?.Dispose();
        if (_app is null)
            return;

        _app.StopAsync().GetAwaiter().GetResult();
        _app.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    private IAuthenticationContext Context(string user)
    {
        var context = new Mock<IAuthenticationContext>();
        context.SetupGet(c => c.UserId).Returns(_people[user].Id.ToString("D"));
        context.SetupGet(c => c.Username).Returns(user);
        context.SetupGet(c => c.IsAuthenticated).Returns(true);
        return context.Object;
    }
}
