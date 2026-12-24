using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using FastEndpoints;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Data;
using Fdw.Data.Abstractions;
using Fdw.Operations.Execution;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Pipelines;
using Fdw.Services.Pipelines.Endpoints;
using Fdw.Services.Settings;
using FdwReferencePipelines.Endpoints;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using FdwReference.Tests;
using Fdw.Services.Hosts.Abstractions;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// The three history routes of the ETL host (FDW-6519), read over a run that is stored: each answers the run with the four facts its row states, by name, as the host routes
/// them. The gateway is the only stand-in: it answers the row the way the operational store would. What FDW's mapping test cannot show, and the first rig read of the host
/// missed because it asked the execution tracker's routes instead, is that the route a caller reads returns the person, the run mode, the host and the slot.
/// The store answers a read the way the operational store would, with the rows whose tenant the read's filter asks for, so what a caller of another tenant reads is nothing of the run (FDW-9209).
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class PipelineHistoryRoutesTests : IAsyncLifetime
{
    private static readonly Guid RunId = Guid.Parse("01a1eaa6-591e-7908-b7a3-ad540fdf1804");
    private static readonly Guid Person = Guid.Parse("00000000-0000-0000-0000-0000000000e5");
    private static readonly Guid TenantOfTheRun = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AnotherTenant = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private const string Pipeline = "scratch-sample-pipeline";

    private readonly Mock<IDataGateway> _gateway = new();
    private readonly Mock<IDataGatewayProvider> _gateways = new();
    private readonly PipelineExecutionDbRecord _stored = new()
    {
        Id = RunId,
        TenantId = TenantOfTheRun,
        PipelineName = Pipeline,
        Status = "Succeeded",
        ActingPersonId = Person,
        RunMode = "Queued",
        ExecutingHost = "FdwReference.Etl.Server",
        ExecutingSlot = null,
    };

    // The tenant the caller acts in: the reach the stand-in scopes give it is that tenant's.
    private Guid _callerTenant = TenantOfTheRun;

    // Set when the caller reaches no tenant at all; then the stand-in scopes answer that reach and the routes refuse.
    private bool _callerReachesNoTenant;

    private WebApplication _app = null!;
    private HttpClient _client = null!;

    /// <summary>Starts the host with the three history endpoints over the stand-in gateway.</summary>
    public async ValueTask InitializeAsync()
    {
        _gateway
            .Setup(g => g.Execute<IEnumerable<PipelineExecutionDbRecord>>(It.IsAny<IDataCommand>(), It.IsAny<DataStoreTarget>(), It.IsAny<CancellationToken>()))
            .Returns<IDataCommand, DataStoreTarget, CancellationToken>((command, _, _) => Task.FromResult<IGenericResult<IEnumerable<PipelineExecutionDbRecord>>>(
                GenericResult<IEnumerable<PipelineExecutionDbRecord>>.Success(StoreHolds(((QueryCommand<PipelineExecutionDbRecord>)command).Filter?.Root) ? [_stored] : [])));
        _gateway
            .Setup(g => g.Execute<IEnumerable<Dictionary<string, object?>>>(It.IsAny<IDataCommand>(), It.IsAny<DataStoreTarget>(), It.IsAny<CancellationToken>()))
            .Returns<IDataCommand, DataStoreTarget, CancellationToken>((command, _, _) => Task.FromResult<IGenericResult<IEnumerable<Dictionary<string, object?>>>>(
                GenericResult<IEnumerable<Dictionary<string, object?>>>.Success(
                    [new Dictionary<string, object?> { ["Total"] = StoreHolds(((QueryCommand<Dictionary<string, object?>>)command).Filter?.Root) ? 1 : 0 }])));
        _gateways.Setup(g => g.ByName(DataGatewayNames.HostServices)).Returns(_gateway.Object);

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication(HeaderScheme.Name)
            .AddScheme<AuthenticationSchemeOptions, HeaderScheme>(HeaderScheme.Name, _ => { });
        builder.Services.AddAuthorization(o =>
            o.AddPolicy("pipelines:read", p => p.RequireClaim("perm", "pipelines:read")));
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(GetPipelineExecutionEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(GetPipelineExecutionEndpoint) || t == typeof(ListPipelineHistoryEndpoint) || t == typeof(GetPipelineHistoryEndpoint);
        });
        builder.Services.AddSingleton(_gateways.Object);
        builder.Services.AddSingleton(Mock.Of<IHostPipelineRuns>(runs => runs.OperationalConnection == "OpsDb"));

        // The caller's reach over rows: the tenant it acts in. A caller with no tenant would reach nothing, which the routes refuse.
        var scopes = new Mock<IExecutionTenantScopes>();
        scopes.Setup(s => s.ToReachRows(It.IsAny<IAuthenticationContext?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => GenericResult<ExecutionTenantScope>.Success(_callerReachesNoTenant ? ExecutionTenantScope.Nothing : ExecutionTenantScope.Only(_callerTenant)));
        builder.Services.AddSingleton(scopes.Object);
        builder.Services.AddSingleton(new Mock<IAuthenticationContextAccessor>().Object);

        // The list route cuts its page by the two pagination settings, which a host reads through its settings provider.
        var settings = new Mock<IEffectiveSettingsProvider>();
        settings.Setup(x => x.Read<int>(SettingDefinitions.MaxPaginationSize, It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<StatedSetting<int>>.Success(StatedSetting<int>.Of(100)));
        settings.Setup(x => x.Read<int>(SettingDefinitions.DefaultPaginationSize, It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<StatedSetting<int>>.Success(StatedSetting<int>.Of(25)));
        builder.Services.AddSingleton(settings.Object);

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        FastEndpointsTestHost.Serve(_app, routePrefix: null, configurator: null);
        await _app.StartAsync(TestContext.Current.CancellationToken);
        _client = _app.GetTestClient();
    }

    /// <summary>Stops the host.</summary>
    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    // Whether the stored run is one the read's filter asks for: every TenantId condition in it names the run's tenant. A read that asks for no tenant holds it as well.
    private bool StoreHolds(IFilterNode? node) => node switch
    {
        null => true,
        FilterGroup group => group.Nodes.All(StoreHolds),
        FilterCondition { PropertyName: "TenantId" } condition => Equals(condition.Value, _stored.TenantId),
        _ => true,
    };

    // The status and the body, parsed, of a caller who may read pipelines.
    private async Task<(HttpStatusCode Status, JsonDocument Body)> Ask(string route)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(route, UriKind.Relative));
        request.Headers.Add(HeaderScheme.Header, "pipelines:read");
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return (response.StatusCode, JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text));
    }

    // The run's record as the route answers it: the body, parsed, of a caller who may read pipelines.
    private async Task<JsonDocument> Read(string route)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(route, UriKind.Relative));
        request.Headers.Add(HeaderScheme.Header, "pipelines:read");
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.ShouldBeTrue(body);
        return JsonDocument.Parse(body);
    }

    private static void ShouldStateTheFourFacts(JsonElement record, string? slot)
    {
        record.GetProperty("actingPersonId").GetGuid().ShouldBe(Person);
        record.GetProperty("runMode").GetString().ShouldBe("Queued");
        record.GetProperty("executingHost").GetString().ShouldBe("FdwReference.Etl.Server");

        // A host off a slot states no slot: the member is null, or not sent, and never a made-up name.
        var stated = record.TryGetProperty("executingSlot", out var executingSlot) && executingSlot.ValueKind != JsonValueKind.Null
            ? executingSlot.GetString()
            : null;
        stated.ShouldBe(slot);

        // The person is actingPersonId, one fact in one field (FDW-6672): no member of the answer states it a second way.
        record.TryGetProperty("executedBy", out _).ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task TheRouteOfOneRunStatesThePersonTheRunModeTheHostAndNoSlotForAHostOffASlot()
    {
        using var body = await Read($"/etl/history/{RunId}");

        body.RootElement.GetProperty("executionId").GetGuid().ShouldBe(RunId);
        ShouldStateTheFourFacts(body.RootElement, slot: null);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task TheRouteOfOneRunStatesTheSlotThatRanItWhenTheHostWasOnOne()
    {
        _stored.ExecutingSlot = "b";

        using var body = await Read($"/etl/history/{RunId}");

        ShouldStateTheFourFacts(body.RootElement, slot: "b");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task TheListOfRunsStatesTheFourFactsOfEachRun()
    {
        using var body = await Read("/etl/history");

        var run = body.RootElement.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        ShouldStateTheFourFacts(run, slot: null);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task TheHistoryOfOnePipelineStatesTheFourFactsOfEachRun()
    {
        using var body = await Read($"/etl/pipelines/{Pipeline}/history");

        var run = body.RootElement.EnumerateArray().ShouldHaveSingleItem();
        ShouldStateTheFourFacts(run, slot: null);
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

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task ACallerOfAnotherTenantReadsNoneOfTheRunsOfThisOneOnAnyOfTheThreeRoutes()
    {
        _callerTenant = AnotherTenant;

        var list = await Ask("/etl/history");
        var ofOnePipeline = await Ask($"/etl/pipelines/{Pipeline}/history");
        var ofOneRun = await Ask($"/etl/history/{RunId}");
        var ofAMissingRun = await Ask($"/etl/history/{Guid.CreateVersion7()}");

        list.Status.ShouldBe(HttpStatusCode.OK);
        list.Body.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
        list.Body.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        ofOnePipeline.Status.ShouldBe(HttpStatusCode.OK);
        ofOnePipeline.Body.RootElement.GetArrayLength().ShouldBe(0);

        // A run of another tenant answers as a run that does not exist: the same status, no difference a caller can read.
        ofOneRun.Status.ShouldBe(HttpStatusCode.NotFound);
        ofOneRun.Status.ShouldBe(ofAMissingRun.Status);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task ACallerThatReachesNoTenantIsRefusedWithTheCodedAnswerOnTheThreeRoutesAndNeverGivenAnEmptyList()
    {
        _callerReachesNoTenant = true;

        var list = await Ask("/etl/history");
        var ofOnePipeline = await Ask($"/etl/pipelines/{Pipeline}/history");
        var ofOneRun = await Ask($"/etl/history/{RunId}");

        list.Status.ShouldBe(HttpStatusCode.Forbidden);
        ofOnePipeline.Status.ShouldBe(HttpStatusCode.Forbidden);
        ofOneRun.Status.ShouldBe(HttpStatusCode.Forbidden);
        list.Body.RootElement.ToString().ShouldContain("PIPELINESANSWERS-100014");
        ofOnePipeline.Body.RootElement.ToString().ShouldContain("PIPELINESANSWERS-100014");
        ofOneRun.Body.RootElement.ToString().ShouldContain("PIPELINESANSWERS-100014");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task TheCallerOfTheRunsTenantReadsTheRunOnTheThreeRoutes()
    {
        var list = await Ask("/etl/history");
        var ofOnePipeline = await Ask($"/etl/pipelines/{Pipeline}/history");
        var ofOneRun = await Ask($"/etl/history/{RunId}");

        list.Body.RootElement.GetProperty("items").GetArrayLength().ShouldBe(1);
        ofOnePipeline.Body.RootElement.GetArrayLength().ShouldBe(1);
        ofOneRun.Status.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Etl")]
    public async Task TheAnswerHasNoExecutedByMember()
    {
        // FDW-6672: the record has no ExecutedBy property any more, so a row written before 1.6.0 that still holds a name in the column being dropped cannot reach the answer: the mapper reads
        // the columns the record declares. The route states the person as ActingPersonId alone.
        using var body = await Read($"/etl/history/{RunId}");

        body.RootElement.TryGetProperty("executedBy", out _).ShouldBeFalse();
        ShouldStateTheFourFacts(body.RootElement, slot: null);
    }
}
