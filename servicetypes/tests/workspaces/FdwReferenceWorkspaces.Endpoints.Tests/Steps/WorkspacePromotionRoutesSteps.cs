using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using FastEndpoints;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Configuration;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Abstractions;
using Fdw.Services.Workspaces.Promotions;
using Fdw.Services.Workspaces.Results;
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
/// The steps of WorkspacePromotionRoutes.feature (FDW-9074): the real promote and list endpoints, routed as a host routes them, over the real
/// <see cref="WorkspacePromotion"/> with its real refusals. Only what lies outside the service is stood in, as the service scenarios stand it in: the workspace reads, the
/// access policy, the owner gate, the movers of the kinds, the open questions and the unit of work, which keeps the promotion rows and moves the owning rows in memory.
/// </summary>
[Binding]
internal sealed class WorkspacePromotionRoutesSteps(HostAnswer hostAnswer) : IAsyncDisposable
{
    private const string UserHeader = "X-Test-User";

    private static readonly Guid TenantId = Guid.Parse("0193f200-0000-7000-8000-0000000000a1");
    private static readonly Guid OtherTenantId = Guid.Parse("0193f200-0000-7000-8000-0000000000a2");
    private static readonly Guid OrganizationId = Guid.Parse("0193f200-0000-7000-8000-0000000000b1");
    private static readonly Guid OtherOrganizationId = Guid.Parse("0193f200-0000-7000-8000-0000000000b2");

    private readonly Dictionary<string, IWorkspaceImplementationConfiguration> _workspaces = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Guid> _users = new(StringComparer.Ordinal);
    private readonly HashSet<string> _writers = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Kind, string Name), Item> _items = [];
    private readonly Dictionary<Guid, Item> _itemsById = [];
    private readonly List<WorkspacePromotionRecord> _records = [];
    private readonly HashSet<Guid> _committed = [];
    private readonly List<WorkspaceOpenQuestion> _openQuestions = [];
    private readonly CallerAccessor _caller = new();
    private string _callerName = string.Empty;
    private WebApplication? _app;

    [Given("a host serving the promotion routes, with the development workspace {string} and the data workspace {string} of one tenant, both written by {string} and only viewed by {string}")]
    public async Task Hosted(string development, string permanent, string writer, string viewer)
    {
        Add(development, holdsDevelopmentWork: true, TenantId);
        Add(permanent, holdsDevelopmentWork: false, TenantId);
        _users[writer] = Guid.CreateVersion7();
        _users[viewer] = Guid.CreateVersion7();
        _writers.Add(writer);

        var promotion = new WorkspacePromotion(
            Workspaces(), Access(), Gate(), new WorkspaceResourceMovers(Movers()), _caller, Records(), PromotionServices(), "PlatformConfiguration", "workspace");
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication(HeaderScheme.Name)
            .AddScheme<AuthenticationSchemeOptions, HeaderScheme>(HeaderScheme.Name, _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddFastEndpoints(o =>
        {
            o.Assemblies = [typeof(PromoteWorkspaceItemsEndpoint).Assembly];
            o.DisableAutoDiscovery = true;
            o.Filter = t => t == typeof(PromoteWorkspaceItemsEndpoint) || t == typeof(ListWorkspacePromotionsEndpoint);
        });
        builder.Services.AddSingleton<IWorkspacePromotion>(promotion);

        _app = builder.Build();
        _app.UseAuthentication();
        _app.UseAuthorization();
        FastEndpointsTestHost.Serve(_app, routePrefix: "api/v1", configurator: null);
        await _app.StartAsync(TestContext.Current.CancellationToken);
    }

    [Given("{string} owns the data set {string} and the data store {string}")]
    public void OwnsADataSetAndAStore(string workspace, string dataSet, string store)
    {
        Owns(workspace, "DataSet", dataSet);
        Owns(workspace, "DataStore", store);
    }

    [Given("{string} owns the data set {string}")]
    public void OwnsADataSet(string workspace, string dataSet) => Owns(workspace, "DataSet", dataSet);

    [Given("{string} owns the pipeline {string}")]
    public void OwnsAPipeline(string workspace, string pipeline) => Owns(workspace, "Pipeline", pipeline);

    [Given("{string} owns the data container {string}, a kind this host registers no mover for")]
    public void OwnsAContainer(string workspace, string container) => Owns(workspace, "DataContainer", container);

    [Given("{string} does not own the data store {string}")]
    public void DoesNotOwnTheStore(string workspace, string store) => Stand("DataStore", store);

    [Given("the data set {string} is owned by {string} and reads the data set {string}")]
    public void ADataSetThatReads(string dataSet, string workspace, string reads)
    {
        var reached = Stated("DataSet", reads);
        Owns(workspace, "DataSet", dataSet).Reaches.Add(new PromotionDependency(WorkspaceItemTypes.ByName("DataSet"), reached.Id, reached.Name));
    }

    [Given("a Data Development workspace {string} of the same tenant, written by {string}")]
    public void ADevelopmentWorkspace(string name, string writer)
    {
        Add(name, holdsDevelopmentWork: true, TenantId);
        _writers.Add(writer);
    }

    [Given("the data workspace {string} of another tenant, written by {string}")]
    public void AForeignWorkspace(string name, string writer)
    {
        Add(name, holdsDevelopmentWork: false, OtherTenantId);
        _writers.Add(writer);
    }

    [Given("{string} is archived, not Active")]
    public void IsArchived(string workspace) => _workspaces[workspace].Status = "Archived";

    [Given("{string} belongs to another organization")]
    public void BelongsToAnotherOrganization(string workspace) => _workspaces[workspace].OrganizationId = OtherOrganizationId;

    [Given("the question {string} about the data set {string} is not answered")]
    public void AnOpenQuestion(string question, string dataSet) =>
        _openQuestions.Add(new WorkspaceOpenQuestion(Guid.CreateVersion7(), "DataSet", Stated("DataSet", dataSet).Id, question, _users.Values.First()));

    [Given("{string} has promoted the data set {string} from {string} to {string}")]
    public async Task HasPromoted(string user, string dataSet, string source, string target)
    {
        await Promote(user, source, target, [("DataSet", Stated("DataSet", dataSet).Id)]);
        ((int)hostAnswer.Response.ShouldNotBeNull().StatusCode).ShouldBe(200, hostAnswer.Body);
    }

    [When("{string} promotes the data set {string} from {string} to {string}")]
    public Task PromoteADataSet(string user, string dataSet, string source, string target) => Promote(user, source, target, [("DataSet", Stated("DataSet", dataSet).Id)]);

    [When("{string} promotes the data store {string} from {string} to {string}")]
    public Task PromoteAStore(string user, string store, string source, string target) => Promote(user, source, target, [("DataStore", Stated("DataStore", store).Id)]);

    [When("{string} promotes the data set {string} and the data store {string} from {string} to {string}")]
    public Task PromoteADataSetAndAStore(string user, string dataSet, string store, string source, string target) =>
        Promote(user, source, target, [("DataSet", Stated("DataSet", dataSet).Id), ("DataStore", Stated("DataStore", store).Id)]);

    [When("{string} promotes the data sets {string} and {string} from {string} to {string}")]
    public Task PromoteTwoDataSets(string user, string first, string second, string source, string target) =>
        Promote(user, source, target, [("DataSet", Stated("DataSet", first).Id), ("DataSet", Stated("DataSet", second).Id)]);

    [When("{string} promotes the pipeline {string} from {string} to {string}")]
    public Task PromoteAPipeline(string user, string pipeline, string source, string target) => Promote(user, source, target, [("Pipeline", Stated("Pipeline", pipeline).Id)]);

    [When("{string} promotes the data container {string} from {string} to {string}")]
    public Task PromoteAContainer(string user, string container, string source, string target) =>
        Promote(user, source, target, [("DataContainer", Stated("DataContainer", container).Id)]);

    [When("{string} promotes an item of the kind {string} from {string} to {string}")]
    public Task PromoteAnUnknownKind(string user, string kind, string source, string target) => Promote(user, source, target, [(kind, Guid.CreateVersion7())]);

    [When("{string} promotes no item from {string} to {string}")]
    public Task PromoteNothing(string user, string source, string target) => Promote(user, source, target, []);

    [When("{string} lists the promotions of {string}")]
    public Task Lists(string user, string workspace) => Send(user, HttpMethod.Get, $"/api/v1/workspaces/{workspace}/promotions", null);

    [Then("the answer lists the refusals {string} and {string} in that order")]
    public void ListsTwoRefusals(string first, string second)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        var refusals = answer.RootElement.GetProperty("refusals").EnumerateArray().ToList();
        refusals.Count.ShouldBe(2, hostAnswer.Body);
        refusals[0].GetProperty("code").GetString().ShouldBe($"Workspaces-{first}", hostAnswer.Body);
        refusals[1].GetProperty("code").GetString().ShouldBe($"Workspaces-{second}", hostAnswer.Body);
        refusals.ShouldAllBe(refusal => !string.IsNullOrWhiteSpace(refusal.GetProperty("message").GetString()), hostAnswer.Body);
    }

    [Then("the answer lists no refusals")]
    public void ListsNoRefusals()
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        answer.RootElement.TryGetProperty("refusals", out _).ShouldBeFalse(hostAnswer.Body);
    }

    [Then("the answer holds one promotion of the data set {string} from {string} to {string} by {string}")]
    public void HoldsOneDataSet(string dataSet, string source, string target, string user) => HoldsOne("DataSet", dataSet, source, target, user);

    [Then("the answer holds one promotion of the data store {string} from {string} to {string} by {string}")]
    public void HoldsOneStore(string store, string source, string target, string user) => HoldsOne("DataStore", store, source, target, user);

    [Then("the workspace received the data set {string} and handed nothing on")]
    public void ReceivedADataSet(string dataSet) => Listed(arrived: [("DataSet", dataSet)], left: []);

    [Then("the workspace received the data store {string} and handed nothing on")]
    public void ReceivedAStore(string store) => Listed(arrived: [("DataStore", store)], left: []);

    [Then("the workspace received the data set {string} and the data store {string}")]
    public void ReceivedADataSetAndAStore(string dataSet, string store) => Listed(arrived: [("DataSet", dataSet), ("DataStore", store)], left: []);

    [Then("the workspace received the data set {string} and the data set {string}")]
    public void ReceivedTwoDataSets(string first, string second) => Listed(arrived: [("DataSet", first), ("DataSet", second)], left: []);

    [Then("the workspace handed on the data set {string} and received nothing")]
    public void HandedOnADataSet(string dataSet) => Listed(arrived: [], left: [("DataSet", dataSet)]);

    [Then("{string} still owns the data set {string}")]
    public void StillOwns(string workspace, string dataSet) =>
        _workspaces[workspace].Resources
            .ShouldContain(row => row.ResourceId == Stated("DataSet", dataSet).Id && string.Equals(row.Relationship, "Owns", StringComparison.Ordinal));

    public async ValueTask DisposeAsync()
    {
        if (_app is null)
            return;

        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private void HoldsOne(string kind, string name, string source, string target, string user)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        var promotions = answer.RootElement.GetProperty("promotions").EnumerateArray().ToList();
        promotions.Count.ShouldBe(1, hostAnswer.Body);
        var promotion = promotions[0];
        promotion.GetProperty("resourceType").GetString().ShouldBe(kind, hostAnswer.Body);
        promotion.GetProperty("resourceId").GetGuid().ShouldBe(Stated(kind, name).Id, hostAnswer.Body);
        promotion.GetProperty("label").GetString().ShouldBe(name, hostAnswer.Body);
        promotion.GetProperty("fromWorkspaceId").GetGuid().ShouldBe(_workspaces[source].Id, hostAnswer.Body);
        promotion.GetProperty("toWorkspaceId").GetGuid().ShouldBe(_workspaces[target].Id, hostAnswer.Body);
        promotion.GetProperty("promotedByUserId").GetGuid().ShouldBe(_users[user], hostAnswer.Body);
    }

    // The listing holds exactly these items under arrived and these under left, each stating its kind and id.
    private void Listed(IReadOnlyList<(string Kind, string Name)> arrived, IReadOnlyList<(string Kind, string Name)> left)
    {
        using var answer = JsonDocument.Parse(hostAnswer.Body);
        Expected(answer.RootElement.GetProperty("arrived"), arrived);
        Expected(answer.RootElement.GetProperty("left"), left);
    }

    private void Expected(JsonElement listed, IReadOnlyList<(string Kind, string Name)> expected)
    {
        var found = listed.EnumerateArray().Select(row => (row.GetProperty("resourceType").GetString(), row.GetProperty("resourceId").GetGuid())).ToList();
        found.Count.ShouldBe(expected.Count, hostAnswer.Body);
        foreach (var (kind, name) in expected)
            found.ShouldContain((kind, Stated(kind, name).Id), hostAnswer.Body);
    }

    private Task Promote(string user, string source, string target, IReadOnlyList<(string Kind, Guid Id)> items)
    {
        var body = JsonSerializer.Serialize(new { target, items = items.Select(item => new { kind = item.Kind, id = item.Id }) });
        return Send(user, HttpMethod.Post, $"/api/v1/workspaces/{source}/promotions", body);
    }

    private async Task Send(string user, HttpMethod method, string route, string? json)
    {
        _callerName = user;
        _caller.Current = Context(_users[user]);
        using var client = _app.ShouldNotBeNull().GetTestClient();
        using var request = new HttpRequestMessage(method, new Uri(route, UriKind.Relative));
        request.Headers.Add(UserHeader, user);
        if (json is not null)
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        hostAnswer.Response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        hostAnswer.Body = await hostAnswer.Response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static IAuthenticationContext Context(Guid userId)
    {
        var context = new Mock<IAuthenticationContext>();
        context.SetupGet(c => c.UserId).Returns(userId.ToString("D"));
        context.SetupGet(c => c.IsAuthenticated).Returns(true);
        return context.Object;
    }

    private IWorkspaceImplementationConfiguration Add(string name, bool holdsDevelopmentWork, Guid tenant)
    {
        var workspace = new WorkspaceConfiguration
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            HoldsDevelopmentWork = holdsDevelopmentWork,
            AcceptsPromotions = !holdsDevelopmentWork,
            Domain = "Workspace",
            Implementation = WorkspaceConfigurationProvider.ImplementationName,
            Status = "Active",
            TenantId = tenant,
            OrganizationId = OrganizationId,
            ItemTypes = [.. WorkspaceItemTypes.All().Where(type => type.Listing.PartOf is null).Select(type => new WorkspaceItemTypeConfiguration { Id = Guid.CreateVersion7(), Name = type.Name })],
        };
        return _workspaces[name] = workspace;
    }

    // An item of a kind that nobody owns yet.
    private Item Stand(string kind, string name)
    {
        if (_items.TryGetValue((kind, name), out var known))
            return known;

        var item = new Item(name, kind, Guid.CreateVersion7());
        _items[(kind, name)] = item;
        _itemsById[item.Id] = item;
        return item;
    }

    private Item Stated(string kind, string name) =>
        _items.TryGetValue((kind, name), out var known) ? known : throw new InvalidOperationException($"The scenario states no {kind} '{name}'.");

    // A workspace owns an item: its Owns row, as the workspace is read.
    private Item Owns(string workspace, string kind, string name)
    {
        var item = Stand(kind, name);
        _workspaces[workspace].Resources.Add(OwnsRow(item));
        return item;
    }

    private static WorkspaceResourceConfiguration OwnsRow(Item item) =>
        new() { Id = Guid.CreateVersion7(), Name = item.Name, ResourceType = item.Kind, ResourceId = item.Id, Relationship = "Owns" };

    // The workspace provider the service reads through: a name is a workspace the scenario stated or nothing, and the unit of work keeps the target's new promotion
    // rows and moves the owning rows, which the real unit writes in one transaction.
    private IWorkspaceConfigurationProvider Workspaces()
    {
        var provider = new Mock<IWorkspaceConfigurationProvider>();
        provider
            .Setup(p => p.Get(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string name, CancellationToken _) =>
                GenericResult<IWorkspaceImplementationConfiguration>.Success(_workspaces.TryGetValue(name, out var found) ? found : null!));
        provider
            .Setup(p => p.UpdateAlongside(
                It.IsAny<IWorkspaceImplementationConfiguration>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<Func<ConfigurationWriteScope, CancellationToken, Task<IGenericResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((IWorkspaceImplementationConfiguration target, string _, string _, string _, Func<ConfigurationWriteScope, CancellationToken, Task<IGenericResult>> _, CancellationToken _) =>
            {
                Commit(target);
                return Task.FromResult<IGenericResult>(GenericResult.Success());
            });
        return provider.Object;
    }

    private void Commit(IWorkspaceImplementationConfiguration target)
    {
        foreach (var promoted in target.Promotions.Where(promotion => _committed.Add(promotion.Id)).ToList())
        {
            _records.Add(new WorkspacePromotionRecord(
                promoted.Id, promoted.Name, promoted.FromWorkspaceId, target.Id, promoted.ResourceType, promoted.ResourceId, promoted.PromotedByUserId, promoted.PromotedAt));
            var source = _workspaces.Values.Single(workspace => workspace.Id == promoted.FromWorkspaceId);
            foreach (var row in source.Resources.Where(row => row.ResourceId == promoted.ResourceId && string.Equals(row.Relationship, "Owns", StringComparison.Ordinal)).ToList())
                source.Resources.Remove(row);

            target.Resources.Add(OwnsRow(_itemsById[promoted.ResourceId]));
        }
    }

    // The caller sees the workspaces of their own tenant and no others; they write where they are a writer. A workspace they cannot see is a 404, one they can see
    // and not write a 403, as the policy gives them.
    private IWorkspaceAccessPolicy Access()
    {
        var policy = new Mock<IWorkspaceAccessPolicy>();
        policy
            .Setup(p => p.MayView(It.IsAny<IWorkspaceImplementationConfiguration>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IWorkspaceImplementationConfiguration workspace, CancellationToken _) => Viewable(workspace));
        policy
            .Setup(p => p.MayWrite(It.IsAny<IWorkspaceImplementationConfiguration>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IWorkspaceImplementationConfiguration workspace, CancellationToken _) => Writable(workspace));
        policy
            .Setup(p => p.MayManageItems(It.IsAny<IWorkspaceImplementationConfiguration>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IWorkspaceImplementationConfiguration workspace, string _, CancellationToken _) => Writable(workspace));
        policy
            .Setup(p => p.MayAddItems(It.IsAny<IWorkspaceImplementationConfiguration>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IWorkspaceImplementationConfiguration workspace, string _, CancellationToken _) => Writable(workspace));
        return policy.Object;
    }

    private IGenericResult Writable(IWorkspaceImplementationConfiguration workspace)
    {
        var viewable = Viewable(workspace);
        return viewable.IsFailure || _writers.Contains(_callerName)
            ? viewable
            : GenericResult.Failure(
                WorkspacesResultCodes.ByName("WorkspaceWriteNotPermitted"), NullLogger.Instance,
                ResultDetails.Create("name", workspace.Name, "reason", "the caller is not a writer of the workspace"));
    }

    private static IGenericResult Viewable(IWorkspaceImplementationConfiguration workspace) =>
        workspace.TenantId == TenantId
            ? GenericResult.Success()
            : GenericResult.Failure(
                WorkspacesResultCodes.ByName("WorkspaceNotVisible"), NullLogger.Instance, ResultDetails.Create("name", workspace.Name, "reason", "no such workspace"));

    // Who may release an owned item is the owner's decision; here every release is let through and the change runs.
    private static IWorkspaceOwnedItemGate Gate()
    {
        var gate = new Mock<IWorkspaceOwnedItemGate>();
        gate
            .Setup(g => g.Release(
                It.IsAny<IWorkspaceImplementationConfiguration>(), It.IsAny<IReadOnlyList<WorkspaceResourceConfiguration>>(),
                It.IsAny<Func<CancellationToken, Task<IGenericResult>>>(), It.IsAny<CancellationToken>()))
            .Returns((IWorkspaceImplementationConfiguration _, IReadOnlyList<WorkspaceResourceConfiguration> _, Func<CancellationToken, Task<IGenericResult>> change, CancellationToken token) =>
                change(token));
        return gate.Object;
    }

    // The records the committed promotions left, read back by the workspace they moved into or out of, newest first.
    private IWorkspacePromotionRecords Records()
    {
        var records = new Mock<IWorkspacePromotionRecords>();
        records
            .Setup(r => r.Into(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid workspace, CancellationToken _) => Read(record => record.ToWorkspaceId == workspace));
        records
            .Setup(r => r.From(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid workspace, CancellationToken _) => Read(record => record.FromWorkspaceId == workspace));
        records
            .Setup(r => r.Of(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string kind, Guid id, CancellationToken _) => Read(record => record.ResourceId == id && string.Equals(record.ResourceType, kind, StringComparison.Ordinal)));
        return records.Object;
    }

    private IGenericResult<IReadOnlyList<WorkspacePromotionRecord>> Read(Func<WorkspacePromotionRecord, bool> wanted) =>
        GenericResult<IReadOnlyList<WorkspacePromotionRecord>>.Success([.. _records.Where(wanted).OrderByDescending(record => record.PromotedAt)]);

    // What the refusals ask of the host: the setting that holds a promotion while a question about an item is open (declared on) and the questions the scenario states.
    private ServiceProvider PromotionServices()
    {
        var questions = new Mock<IWorkspaceOpenQuestions>();
        questions
            .Setup(q => q.RaisedIn(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => GenericResult<IReadOnlyList<WorkspaceOpenQuestion>>.Success([.. _openQuestions]));
        return new ServiceCollection()
            .AddSingleton(new PromotionSettings(true))
            .AddSingleton(questions.Object)
            .BuildServiceProvider();
    }

    // A mover for the data set kind and one for the data store kind; the kinds that can be promoted and have no mover here (the data container) are left without.
    private List<IWorkspaceResourceMover> Movers() =>
    [
        new StatedMover(WorkspaceItemTypes.ByName("DataSet"), _itemsById),
        new StatedMover(WorkspaceItemTypes.ByName("DataStore"), _itemsById),
    ];

    private sealed record Item(string Name, string Kind, Guid Id)
    {
        public List<PromotionDependency> Reaches { get; } = [];
    }

    /// <summary>The mover of one kind: it reads what the scenario states of the item, refuses nothing, and writes nothing of its own.</summary>
    private sealed class StatedMover(IWorkspaceItemType kind, IReadOnlyDictionary<Guid, Item> items) : IWorkspaceResourceMover
    {
        public IWorkspaceItemType Kind => kind;

        public Task<IGenericResult<IPreparedMove>> Prepare(PromotionMoveRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(GenericResult<IPreparedMove>.Success(new Prepared(items[request.ItemId])));

        private sealed class Prepared(Item item) : IPreparedMove
        {
            public string Label => item.Name;

            public IReadOnlyList<PromotionDependency> Reaches => item.Reaches;

            public IReadOnlyList<IGenericResult> Refusals => [];

            public Task<IGenericResult> Move(ConfigurationWriteScope unit, CancellationToken cancellationToken = default) => Task.FromResult<IGenericResult>(GenericResult.Success());
        }
    }

    /// <summary>The caller the next request is made by, which the service reads the promoting user from.</summary>
    private sealed class CallerAccessor : IAuthenticationContextAccessor
    {
        public IAuthenticationContext? Current { get; set; }
    }

    /// <summary>Authenticates a caller who names a user in one header; no header, no identity.</summary>
    private sealed class HeaderScheme(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string Name = "Test";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(UserHeader, out var user))
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, user.ToString())], Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Name)));
        }
    }
}
