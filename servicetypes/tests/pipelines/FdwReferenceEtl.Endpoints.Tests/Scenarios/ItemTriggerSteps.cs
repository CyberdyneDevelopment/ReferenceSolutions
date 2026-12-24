using System.Security.Claims;
using Fdw.Claims.Abstractions;
using Fdw.Messages;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Operations.Abstractions.TypeCollections.Execution;
using Fdw.Operations.Execution;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Authorization.Abstractions;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Etl.Abstractions;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Etl.Execution;
using Fdw.Services.Hosts.Abstractions;
using Fdw.Services.Etl.Projects.Abstractions;
using Fdw.Services.Etl.Projects.Abstractions.Configuration;
using Fdw.Services.Etl.Projects.Execution;
using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Pipelines.Abstractions;
using Fdw.Services.Pipelines.Abstractions.Runs;
using Fdw.Services.Pipelines.Notifications;
using Fdw.Data.DataSets.Abstractions;
using FdwReferenceEtlJobs.Endpoints;
using FdwReferenceEtlJobs.Endpoints.Logging;
using FdwReferenceEtlJobs.Endpoints.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;

namespace FdwReferenceEtl.Endpoints.Tests.Scenarios;

/// <summary>
/// The steps of ItemTriggers.feature (FDW-9533): the trigger of each execution item type, found by the type it starts and by the type it records a run as, and
/// a run started through a project trigger and a pipeline trigger with the services of a request.
/// </summary>
[Binding]
internal sealed class ItemTriggerSteps
{
    private readonly Dictionary<string, Guid> _tenants = new(StringComparer.Ordinal);
    private readonly Mock<IExecutionTracker> _tracker = new();
    private readonly Mock<IOrchestrationNodeConfigurationProvider> _projects = new(MockBehavior.Strict);
    private readonly Mock<IEffectivePolicyResolver> _policies = new(MockBehavior.Strict);
    private IItemTrigger? _found;
    private ClaimsPrincipal? _caller;
    private IGenericResult<UnifiedTriggerResponse>? _answer;
    private IGenericResult? _released;

    public ItemTriggerSteps()
    {
        _tracker
            .Setup(t => t.CreateItem(It.IsAny<IExecutionItemType>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<Guid?>(), It.IsAny<DateTimeOffset?>(), It.IsAny<Guid?>(),
                It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<IReadOnlyDictionary<string, object?>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                var item = new Mock<IExecutionItem>();
                item.SetupGet(i => i.Id).Returns(Guid.NewGuid());
                return GenericResult<IExecutionItem>.Success(item.Object);
            });
    }

    [When("the trigger of the execution item type {string} is looked up")]
    public void WhenLookedUpByType(string type) => _found = ItemTriggers.ByItemTypeName(ExecutionItemTypes.ByName(type).Name);

    [When("the trigger that records a run as {string} is looked up")]
    public void WhenLookedUpByRecordedType(string type) => _found = ItemTriggers.ByRecordedItemTypeName(ExecutionItemTypes.ByName(type).Name);

    [Then("the trigger found is {string}")]
    public void ThenFound(string trigger)
    {
        var found = Assert.IsAssignableFrom<IItemTrigger>(_found);
        Assert.Equal(trigger, ReferenceEquals(found, ItemTriggers.NotFound) ? "NotFound" : found.Name);
    }

    [Given("the project {string}, whose policy requires no approval")]
    public void GivenAProject(string name)
    {
        var project = new Mock<IOrchestrationNodeImplementationConfiguration>();
        project.SetupGet(p => p.Id).Returns(Guid.NewGuid());
        project.SetupGet(p => p.Name).Returns(name);
        _projects
            .Setup(p => p.Get(name, It.IsAny<int>(), It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IOrchestrationNodeImplementationConfiguration>.Success(project.Object));
        _policies
            .Setup(p => p.ResolveForRootNode(project.Object, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ExecutionPolicySnapshot>.Success(new ExecutionPolicySnapshot("StopAll", "StopAll", 1, false, false, false, null)));
    }

    [Given("a person of the tenant {string} calls")]
    public void GivenAPerson(string tenant) => _caller = new ClaimsPrincipal(new ClaimsIdentity(
        [new Claim(ClaimDefinitions.sub.Name, Guid.NewGuid().ToString()), new Claim(ClaimDefinitions.tenantId.Name, Tenant(tenant).ToString())], "Test"));

    [When("the project trigger starts {string} from the trigger source {string}")]
    public async Task WhenAProjectStarts(string name, string source)
    {
        var services = new ServiceCollection();
        services.AddSingleton(_tracker.Object);
        services.AddSingleton(_projects.Object);
        services.AddSingleton(_policies.Object);
        services.AddSingleton(new ProjectExecutionQueue(1));
        _answer = await ItemTriggers.ByItemTypeName(ExecutionItemTypes.Project.Name)
            .Trigger(new UnifiedTriggerRequest { Name = name, TriggerSource = source }, Context(services), TestContext.Current.CancellationToken);
    }

    [When("the pipeline trigger starts a pipeline stated by both its id and its name")]
    public async Task WhenAPipelineStatedTwiceStarts()
    {
        // Strict mocks: the refusal comes before any of them is called.
        var services = new ServiceCollection();
        services.AddSingleton(_tracker.Object);
        services.AddSingleton(new Mock<IPipelineRunAcceptance>(MockBehavior.Strict).Object);
        services.AddSingleton(new Mock<IEtlPipelineProvider>(MockBehavior.Strict).Object);
        services.AddSingleton(new Mock<IPipelineConfigurationProvider>(MockBehavior.Strict).Object);
        services.AddSingleton<IAuthenticationContextAccessor>(new AuthenticationContextAccessor());
        services.AddSingleton(new Mock<IPipelineRuns>(MockBehavior.Strict).Object);
        services.AddSingleton(new Mock<IPipelineRunHolds>(MockBehavior.Strict).Object);
        services.AddSingleton(new Mock<IPipelineStatusBroadcaster>(MockBehavior.Strict).Object);
        services.AddSingleton(new PipelineRunAuthority(
            new Mock<IRoleGrants>(MockBehavior.Strict).Object,
            new Mock<IDataSetConfigurationProvider>(MockBehavior.Strict).Object,
            new Mock<IConnectionConfigurationProvider>(MockBehavior.Strict).Object,
            new Mock<IDataStoreProvider>(MockBehavior.Strict).Object,
            new Mock<IUnrecordedContainerJudgment>(MockBehavior.Strict).Object,
            new Mock<IDataSetNestingCheck>(MockBehavior.Strict).Object,
            new Mock<IDataStoreRunWrites>(MockBehavior.Strict).Object,
            new Mock<ITenantProvider>(MockBehavior.Strict).Object,
            new AuthenticationContextAccessor()));
        services.AddSingleton(new Mock<IScheduleRunAs>(MockBehavior.Strict).Object);
        services.AddSingleton(new Mock<IManualTriggerTenants>(MockBehavior.Strict).Object);
        services.AddSingleton(new Mock<IPipelineTenants>(MockBehavior.Strict).Object);
        _answer = await ItemTriggers.ByItemTypeName(ExecutionItemTypes.Pipeline.Name)
            .Trigger(new UnifiedTriggerRequest { Id = Guid.NewGuid(), Name = "monthly-sales", TriggerSource = "Api", RunRoles = ["analyst"] }, Context(services),
                TestContext.Current.CancellationToken);
    }

    [Then("the run was recorded once, as a {string} run, under the tenant {string}")]
    public void ThenRecorded(string type, string tenant)
    {
        var created = Assert.Single(_tracker.Invocations, i => string.Equals(i.Method.Name, nameof(IExecutionTracker.CreateItem), StringComparison.Ordinal));
        Assert.Equal((ExecutionItemTypes.ByName(type).Name, (Guid?)Tenant(tenant)), (((IExecutionItemType)created.Arguments[0]).Name, (Guid?)created.Arguments[2]));
    }

    [Then("the answer's status is {string}")]
    public void ThenStatus(string status)
    {
        var answer = Answer();
        Assert.True(answer.IsSuccess, answer.CurrentMessage);
        Assert.Equal(status, Assert.IsType<UnifiedTriggerResponse>(answer.Value).Status);
    }

    [Then("the start is refused because a pipeline is stated by exactly one of its id or its name")]
    public void ThenRefused()
    {
        var answer = Answer();
        Assert.True(answer.IsFailure);
        var expected = EtlServerLog.PipelineNameRequiredForTrigger(NullLogger.Instance).Code;
        Assert.Contains(answer.Messages, message => string.Equals(message.Code, expected, StringComparison.Ordinal));
    }

    [When("a held {string} run is released")]
    public async Task WhenAHeldRunIsReleased(string type)
    {
        var held = new Mock<IExecutionItem>();
        held.SetupGet(i => i.Id).Returns(Guid.NewGuid());
        held.SetupGet(i => i.ItemType).Returns(ExecutionItemTypes.ByName(type));
        _released = await ItemTriggers.Release(held.Object, Context(new ServiceCollection()), TestContext.Current.CancellationToken);
    }

    [Then("the release is refused with the code {string}, which says {string}")]
    public void ThenTheReleaseIsRefused(string code, string says)
    {
        var released = _released is { } result ? result : throw new InvalidOperationException("Nothing was released; the scenario's When releases it.");
        Assert.True(released.IsFailure);
        var refused = Assert.Single(released.Messages);
        Assert.Equal(code, refused.Code);
        Assert.Contains(says, refused.Message, StringComparison.Ordinal);
    }

    [Then("the tracker recorded no run")]
    public void ThenNoneRecorded() => Assert.DoesNotContain(_tracker.Invocations, i => string.Equals(i.Method.Name, nameof(IExecutionTracker.CreateItem), StringComparison.Ordinal));

    private ItemTriggerContext Context(ServiceCollection services) =>
        new(_caller is { } caller ? caller : throw new InvalidOperationException("The scenario states no caller; a Given states one."), services.BuildServiceProvider(), NullLogger.Instance);

    private IGenericResult<UnifiedTriggerResponse> Answer() =>
        _answer is { } answer ? answer : throw new InvalidOperationException("Nothing was started; the scenario's When starts it.");

    private Guid Tenant(string name)
    {
        if (!_tenants.TryGetValue(name, out var id))
        {
            id = Guid.NewGuid();
            _tenants[name] = id;
        }

        return id;
    }
}
