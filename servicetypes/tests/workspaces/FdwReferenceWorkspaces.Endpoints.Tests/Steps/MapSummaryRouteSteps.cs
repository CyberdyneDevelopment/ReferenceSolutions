using System;
using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using FastEndpoints;
using Fdw.Commands.Data.Abstractions;
using Fdw.Configuration;
using Fdw.Data.Abstractions;
using Fdw.Data.Abstractions.Mappers.PocoMappers;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Operations;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Configuration;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Configuration;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Configuration;
using Fdw.Services.Descriptions;
using Fdw.Services.Descriptions.Abstractions;
using Fdw.Services.Pipelines;
using Fdw.Services.Scheduling;
using Fdw.Services.Workspaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Reqnroll;
using FdwReference.Tests;

namespace FdwReferenceWorkspaces.Endpoints.Tests.Steps;

/// <summary>
/// The steps of MapSummaryRoute.feature (FDW-8515): the real <see cref="GetMapSummaryEndpoint"/>, routed as a host routes it, over the real connection, evaluation
/// (whose Quality evaluations are the quality rules, FDW-9497), schedule and pipeline providers. Only the configuration store behind them (one gateway answering the total of each table), the data set and data store
/// providers, and the workspace access are stood in for.
/// </summary>
[Binding]
internal sealed class MapSummaryRouteSteps(HostAnswer hostAnswer) : IAsyncDisposable
{
    private const string StoreName = "PlatformConfiguration";

    private static readonly (string Path, string Table)[] Tables =
        [("conn", "Connection"), ("workflow", "Evaluation"), ("sched", "Schedule"), ("pipe", "Pipeline")];

    private readonly Dictionary<string, int> _totals = [];
    private WebApplication? _app;

    [Given("a host serving the map summary over a store holding {int} connections")]
    public async Task Hosted(int connections)
    {
        _totals["Connection"] = connections;
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication(HeaderScheme.Name)
            .AddScheme<AuthenticationSchemeOptions, HeaderScheme>(HeaderScheme.Name, _ => { });
        builder.Services.AddAuthorization(o => o.AddPolicy("pipelines:read", p => p.RequireClaim("perm", "pipelines:read")));
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(GetMapSummaryEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(GetMapSummaryEndpoint);
        });

        var gateways = new Mock<IConfigurationGatewayProvider>();
        gateways.Setup(p => p.Get(StoreName)).Returns(GenericResult<IConfigurationGateway>.Success(Gateway()));
        PocoMapperRegistration();
        var descriptions = new Mock<IDescriptionWriter>(MockBehavior.Strict).Object;
        var queries = new Mock<IDescriptionQueries>().Object;
        builder.Services.AddSingleton(new ConnectionConfigurationProvider(
            NullLogger<ConnectionConfigurationProvider>.Instance, gateways.Object, StoreName, "conn", "Connection",
            new Lazy<IConfigurationPlacement>(() => new UnavailablePlacement()), descriptions, queries, new Fdw.Services.Configuration.UnavailableAppLinks(),
            new Lazy<Fdw.Services.Connections.Abstractions.IConnectionPurposeGate>(Mock.Of<Fdw.Services.Connections.Abstractions.IConnectionPurposeGate>)));
        builder.Services.AddSingleton(new EvaluationConfigurationProvider(
            NullLogger<EvaluationConfigurationProvider>.Instance, gateways.Object, StoreName, "workflow", "Evaluation", descriptions, new Mock<IDescriptionReader>().Object, queries));
        builder.Services.AddSingleton(new ScheduleConfigurationProvider(
            NullLogger<ScheduleConfigurationProvider>.Instance, gateways.Object, StoreName, "sched", "Schedule", descriptions, queries));
        builder.Services.AddSingleton(new PipelineServiceConfigurationProvider(
            NullLogger<PipelineServiceConfigurationProvider>.Instance, gateways.Object, StoreName, "pipe", "Pipeline",
            new Mock<IConfigurationPlacement>().Object, descriptions, new Mock<IDescriptionReader>().Object, queries, [], new Fdw.Services.Configuration.UnavailableAppLinks()));
        builder.Services.AddSingleton(DataSets());
        builder.Services.AddSingleton(DataStores());
        builder.Services.AddSingleton(new Mock<IWorkspaceConfigurationProvider>().Object);
        builder.Services.AddSingleton(new Mock<IWorkspaceAccessPolicy>().Object);

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        FastEndpointsTestHost.Serve(_app, routePrefix: "api/v1", configurator: null);
        await _app.StartAsync(TestContext.Current.CancellationToken);
    }

    [When("a signed-in caller asks the host for {string}")]
    public async Task Asked(string route)
    {
        using var client = _app.ShouldNotBeNull().GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(route, UriKind.Relative));
        request.Headers.Add(HeaderScheme.Header, "pipelines:read");
        hostAnswer.Response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        hostAnswer.Body = await hostAnswer.Response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    [Then("the answered count of {string} is {int}")]
    public void Counted(string kind, int count)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        answer.RootElement.GetProperty("nodes").GetProperty(kind).GetInt32().ShouldBe(count, hostAnswer.Body);
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is null)
            return;

        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private static void PocoMapperRegistration()
    {
        PocoMapperCollection.RegisterMember(new ConnectionDomainConfigurationPocoMapper());
        PocoMapperCollection.RegisterMember(new DomainConfigurationPocoMapper());
    }

    // One gateway for every table: it answers the total of the table its target names, and the page's rows as none.
    private IConfigurationGateway Gateway()
    {
        var gateway = new Mock<IConfigurationGateway>();
        gateway.SetupGet(g => g.DataStores).Returns([Store()]);
        gateway
            .Setup(g => g.Execute<IEnumerable<Dictionary<string, object?>>>(It.IsAny<IDataCommand>(), It.IsAny<DataStoreTarget>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IDataCommand _, DataStoreTarget target, CancellationToken _) =>
                GenericResult<IEnumerable<Dictionary<string, object?>>>.Success(
                [
                    new Dictionary<string, object?>(StringComparer.Ordinal)
                    {
                        [ConfigurationCommandBase<DomainConfiguration>.CountColumn] = _totals.GetValueOrDefault(target.Container),
                    },
                ]));
        // Moq matches a generic setup by assignability and the LAST matching setup wins: IEnumerable<ConnectionDomainConfiguration> is assignable to IEnumerable<DomainConfiguration>, so the
        // general setup is declared first and the specific ones after it, or a read of the connections or the pipelines would be answered with the general one's return type (InvalidCastException).
        gateway
            .Setup(g => g.Execute<IEnumerable<DomainConfiguration>>(It.IsAny<IDataCommand>(), It.IsAny<DataStoreTarget>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IEnumerable<DomainConfiguration>>.Success([]));
        gateway
            .Setup(g => g.Execute<IEnumerable<ConnectionDomainConfiguration>>(It.IsAny<IDataCommand>(), It.IsAny<DataStoreTarget>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IEnumerable<ConnectionDomainConfiguration>>.Success([]));
        gateway
            .Setup(g => g.Execute<IEnumerable<PipelineDomainConfiguration>>(It.IsAny<IDataCommand>(), It.IsAny<DataStoreTarget>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IEnumerable<PipelineDomainConfiguration>>.Success([]));
        return gateway.Object;
    }

    private static IDataStore Store()
    {
        var store = new Mock<IDataStore>();
        store.SetupGet(s => s.Name).Returns(StoreName);
        foreach (var (path, table) in Tables)
        {
            var field = new Mock<Fdw.Data.Abstractions.IDataField>();
            field.SetupGet(f => f.Name).Returns(nameof(DomainConfiguration.Id));
            var keyField = new Mock<IContainerKeyField>();
            keyField.SetupGet(k => k.LocalField).Returns(field.Object);
            var key = new Mock<IContainerKey>();
            key.SetupGet(k => k.KeyFields).Returns([keyField.Object]);
            var container = new Mock<IDataContainer>();
            container.SetupGet(c => c.Name).Returns(table);
            container.SetupGet(c => c.Keys).Returns([key.Object]);
            var node = new Mock<IDataNodePath>();
            node.Setup(p => p.Container(table)).Returns(GenericResult<IDataContainer>.Success(container.Object));
            store.Setup(s => s.Path(path)).Returns(GenericResult<IDataNodePath>.Success(node.Object));
        }

        return store.Object;
    }

    private static IDataSetConfigurationProvider DataSets()
    {
        var sets = new Mock<IDataSetConfigurationProvider>();
        sets.As<IDomainRecordProvider<DomainConfiguration>>()
            .Setup(r => r.Get(It.IsAny<DomainQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ConfigurationPage<DomainConfiguration>>.Success(
                new ConfigurationPage<DomainConfiguration>(0, 1, false, _ => AsyncEnumerable.Empty<DomainConfiguration>(), 0)));
        return sets.Object;
    }

    private static IDataStoreConfigurationProvider DataStores()
    {
        var stores = new Mock<IDataStoreConfigurationProvider>();
        stores
            .Setup(r => r.Get(It.IsAny<DomainQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ConfigurationPage<DataStoreDomainConfiguration>>.Success(
                new ConfigurationPage<DataStoreDomainConfiguration>(0, 1, false, _ => AsyncEnumerable.Empty<DataStoreDomainConfiguration>(), 0)));
        return stores.Object;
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
