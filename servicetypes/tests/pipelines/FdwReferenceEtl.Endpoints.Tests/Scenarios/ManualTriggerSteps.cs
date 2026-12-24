using Fdw.Results;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Messages;
using Reqnroll;

namespace FdwReferenceEtl.Endpoints.Tests.Scenarios;

/// <summary>
/// The steps of ManualTriggerTenant.feature (FDW-8428, FDW-8737): the server's choice, the pipeline's tenant, the caller's reach and the roles that refuse the run, the
/// trigger by a person or by the scheduler, and where the run was recorded, started and judged. They replace xUnit cases this project held for the trigger (FDW-9523).
/// </summary>
[Binding]
internal sealed class ManualTriggerSteps(ManualTriggerRig rig, TriggerAnswer trigger)
{
    [Given("the server's choice of a manual run's tenant is {string}")]
    public void TheServersChoiceIs(string choice) => rig.Choice = GenericResult<IRunTenantChoice>.Success(RunTenantChoices.ByName(choice));

    [Given("the server's choice of a manual run's tenant cannot be read: {string}")]
    public void TheServersChoiceCannotBeRead(string reason) => rig.Choice = GenericResult<IRunTenantChoice>.Failure(new GenericMessage(reason));

    [Given("the pipeline belongs to {string}")]
    public void ThePipelineBelongsTo(string tenant) => rig.PipelinesTenant = GenericResult<Guid>.Success(ManualTriggerRig.Tenant(tenant));

    [Given("the pipeline's tenant cannot be read: {string}")]
    public void ThePipelinesTenantCannotBeRead(string reason) => rig.PipelinesTenant = GenericResult<Guid>.Failure(new GenericMessage(reason));

    [Given("the pipeline cannot be found")]
    public void ThePipelineCannotBeFound() => rig.PipelineFound = false;

    [Given("the caller may record runs only in {string}")]
    public void TheCallerMayRecordOnlyIn(string tenant) => rig.Reach = ManualTriggerRig.Tenant(tenant);

    [Given("the roles of {string} do not carry the run")]
    public void TheRolesDoNotCarryTheRun(string tenant) => rig.RefusingTenant = ManualTriggerRig.Tenant(tenant);

    [When("a person of {string} triggers the pipeline")]
    public async Task APersonTriggers(string tenant)
        => trigger.Answer = await rig.Build().Trigger(
            ManualTriggerRig.Manual(null), ManualTriggerRig.PersonIn(ManualTriggerRig.Tenant(tenant), false), null, TestContext.Current.CancellationToken);

    [When("a person acting in the global tenant triggers the pipeline")]
    public async Task AGlobalPersonTriggers()
        => trigger.Answer = await rig.Build().Trigger(
            ManualTriggerRig.Manual(null), ManualTriggerRig.PersonIn(ManualTriggerRig.Global, true), null, TestContext.Current.CancellationToken);

    [When("the scheduler triggers the pipeline for {string}")]
    public async Task TheSchedulerTriggers(string tenant)
        => trigger.Answer = await rig.Build().Trigger(
            ManualTriggerRig.Manual(ManualTriggerRig.Tenant(tenant)), ManualTriggerRig.Scheduler(), null, TestContext.Current.CancellationToken);

    [Then("the runs recorded were in {string}")]
    public void TheRunsRecordedWereIn(string tenant) => Assert.Equal<Guid?>(ManualTriggerRig.Tenant(tenant), Assert.Single(rig.Recorded));

    [Then("no run was recorded")]
    public void NoRunWasRecorded() => Assert.Empty(rig.Recorded);

    [Then("one run was started, in {string}")]
    public void OneRunWasStartedIn(string tenant) => Assert.Equal<Guid?>(ManualTriggerRig.Tenant(tenant), Assert.Single(rig.Started).TenantId);

    [Then("no run was started")]
    public void NoRunWasStarted() => Assert.Empty(rig.Started);

    [Then("the pipeline's tenant was read {int} time(s)")]
    public void ThePipelinesTenantWasRead(int times) => Assert.Equal(times, rig.PipelineTenantReads);

    [Then("the choice was read {int} time(s)")]
    public void TheChoiceWasRead(int times) => Assert.Equal(times, rig.ChoiceReads);

    [Then("the run roles were judged in {string} only")]
    public void TheRunRolesWereJudgedIn(string tenant) => Assert.Equal<Guid?>(ManualTriggerRig.Tenant(tenant), Assert.Single(rig.JudgedIn));

    [Then("the run roles were judged in the caller's own context only")]
    public void TheRunRolesWereJudgedInTheCallersContext() => Assert.Null(Assert.Single(rig.JudgedIn));
}
