using Reqnroll;

namespace FdwReferenceEtl.Endpoints.Tests.Scenarios;

/// <summary>The steps of RepeatedFire.feature (FDW-10331).</summary>
[Binding]
internal sealed class RepeatedFireSteps(RelayedTriggerRig rig, TriggerAnswer trigger)
{
    [Given("an earlier call stored a run for the fire")]
    public void AnEarlierCallStoredARun() => rig.EarlierRun = RelayedTriggerRig.OtherRun;

    [Given("another call stores a run for the fire at the same moment")]
    public void AnotherCallStoresARun() => rig.RunStoredMeanwhile = RelayedTriggerRig.OtherRun;

    [Given("the queue is full")]
    public void TheQueueIsFull() => rig.QueueFull = true;

    [Given("a stored run cannot be taken back")]
    public void AStoredRunCannotBeTakenBack() => rig.TakesBack = false;

    [Given("the pipeline requires approval")]
    public void ThePipelineRequiresApproval() => rig.NeedsApproval = true;

    [Then("the trigger answers the other call's run with the status {string}")]
    public void AnswersTheOtherRun(string status) => Answers(RelayedTriggerRig.OtherRun, status);

    [Then("the trigger answers its own run with the status {string}")]
    public void AnswersItsOwnRun(string status) => Answers(rig.Accepted.ShouldHaveSingleItem().Request.ExecutionId, status);

    [Then("the run was stored as waiting for approval")]
    public void StoredAsWaiting() => rig.Accepted.ShouldHaveSingleItem().WaitsForApproval.ShouldBeTrue();

    [Then("the run was started as a stored run that only the live copy starts")]
    public void StartedAsStored()
    {
        var opened = rig.Started.ShouldHaveSingleItem().Opened.ShouldNotBeNull();
        opened.IsStored.ShouldBeTrue();
        opened.StartsOnLiveCopy.ShouldBeTrue();
    }

    private void Answers(Guid run, string status)
    {
        var answer = trigger.Answer.ShouldNotBeNull();
        answer.IsSuccess.ShouldBeTrue(answer.CurrentMessage);
        var response = answer.Value.ShouldNotBeNull();
        response.ExecutionId.ShouldBe(run);
        response.Status.ShouldBe(status);
    }
}
