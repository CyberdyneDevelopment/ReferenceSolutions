using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Etl.Abstractions.Execution;
using Reqnroll;

namespace FdwReferenceEtl.Endpoints.Tests.Scenarios;

/// <summary>
/// The steps of RelayedTriggerTenant.feature (FDW-7410, FDW-7989, FDW-8673): a fire triggered by the scheduler or by a person of a tenant of their own, and the steps
/// the trigger took, in which context, and for which fire the grant was read. They replace xUnit cases this project held for the trigger (FDW-9523).
/// </summary>
[Binding]
internal sealed class RelayedTriggerSteps(RelayedTriggerRig rig, TriggerAnswer trigger)
{
    private IAuthenticationContext? _signedIn;

    [Given("the schedule's grant refuses the fire with the code {string} and the text {string}")]
    public void TheGrantRefuses(string code, string text)
        => rig.Grant = GenericResult<ScheduledRunPerson>.Failure(Mock.Of<IGenericMessage>(m => m.Message == text && m.Code == code));

    [Given("a person of a tenant of their own is signed in")]
    public void APersonIsSignedIn()
    {
        _signedIn = new ClaimsPrincipalAuthenticationContext(RelayedTriggerRig.PersonOfOwnTenant());
        rig.Accessor.Current = _signedIn;
    }

    [When("the scheduler triggers a fire of the pipeline for {string}")]
    public Task TheSchedulerTriggers(string tenant) => Triggered(RelayedTriggerRig.Fire(Tenant(tenant)), RelayedTriggerRig.Scheduler());

    [When("the scheduler triggers a fire of the pipeline that states no tenant")]
    public Task TheSchedulerTriggersNoTenant() => Triggered(RelayedTriggerRig.Fire(null), RelayedTriggerRig.Scheduler());

    [When("the scheduler triggers a fire of the pipeline for the empty tenant")]
    public Task TheSchedulerTriggersTheEmptyTenant() => Triggered(RelayedTriggerRig.Fire(Guid.Empty), RelayedTriggerRig.Scheduler());

    [When("that person triggers a fire of the pipeline for {string}")]
    public Task ThatPersonTriggers(string tenant) => Triggered(RelayedTriggerRig.Fire(Tenant(tenant)), RelayedTriggerRig.PersonOfOwnTenant());

    [Then("the trigger answers the run it recorded")]
    public void TheTriggerAnswersTheRun()
        => Assert.Equal(rig.Accepted.ShouldHaveSingleItem().Request.ExecutionId, Assert.IsAssignableFrom<FdwReferenceEtlJobs.Endpoints.UnifiedTriggerResponse>(Assert.IsAssignableFrom<IGenericResult<FdwReferenceEtlJobs.Endpoints.UnifiedTriggerResponse>>(trigger.Answer).Value).ExecutionId);

    [Then("the steps taken were {string}")]
    public void TheStepsTakenWere(string steps)
        => Assert.Equal(steps.Split(", ", StringSplitOptions.RemoveEmptyEntries), rig.Seen.Select(seen => seen.Step));

    [Then("some steps were taken")]
    public void SomeStepsWereTaken() => Assert.NotEmpty(rig.Seen);

    [Then("the step {string} was not taken")]
    public void TheStepWasNotTaken(string step) => Assert.DoesNotContain(rig.Seen, seen => string.Equals(seen.Step, step, StringComparison.Ordinal));

    [Then("the step {string} was taken before {string}")]
    public void TheStepWasTakenBefore(string first, string second)
    {
        var steps = rig.Seen.Select(seen => seen.Step).ToList();
        Assert.True(steps.IndexOf(first) >= 0 && steps.IndexOf(first) < steps.IndexOf(second), $"'{first}' was not taken before '{second}': {string.Join(", ", steps)}");
    }

    [Then("every step was taken in a view of {string}")]
    public void EveryStepWasTakenInAViewOf(string tenant)
        => Assert.All(rig.Seen, seen => Assert.Equal(Tenant(tenant), Assert.IsType<TenantRunAuthenticationContext>(seen.Context).ActiveTenantId));

    [Then("every step was taken with no context, as no tenant is stated")]
    public void EveryStepWasTakenWithNoContext() => Assert.All(rig.Seen, seen => Assert.Null(seen.Context));

    [Then("every step was taken in the signed-in person's own context")]
    public void EveryStepWasTakenInTheOwnContext() => Assert.All(rig.Seen, seen => Assert.Same(_signedIn, seen.Context));

    [Then("the signed-in person's own context is current afterwards")]
    public void TheOwnContextIsCurrent() => Assert.Same(_signedIn, rig.Accessor.Current);

    [Then("the grant was read for one fire, of no run yet, in {string}, of the pipeline")]
    public void TheGrantWasReadForOneFire(string tenant)
    {
        var fire = Assert.Single(rig.Fires);
        Assert.Null(fire.ExecutionId);
        Assert.Equal<Guid?>(Tenant(tenant), fire.TenantId);
        Assert.Equal(RelayedTriggerRig.PipelineId, fire.PipelineId);
    }

    private static Guid Tenant(string name)
    {
        Assert.Equal("the relayed tenant", name);
        return RelayedTriggerRig.Relayed;
    }

    private async Task Triggered(FdwReferenceEtlJobs.Endpoints.UnifiedTriggerRequest request, System.Security.Claims.ClaimsPrincipal caller)
        => trigger.Answer = await rig.Build().Trigger(request, caller, null, TestContext.Current.CancellationToken);
}
