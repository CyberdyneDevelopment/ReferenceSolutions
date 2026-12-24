using FdwReferenceEtlJobs.Endpoints;
using Reqnroll;

namespace FdwReferenceEtl.Endpoints.Tests.Scenarios;

/// <summary>The steps of RunSchedule.feature (FDW-8474).</summary>
[Binding]
internal sealed class RunScheduleSteps
{
    private static readonly Guid ScheduleId = Guid.Parse("00000000-0000-0000-0000-0000000000d1");

    private readonly RunScheduleRig _rig;

    public RunScheduleSteps(RunScheduleRig rig) => _rig = rig;

    [Given("a request to run {string} that the schedule {string} fired")]
    public void ARequestAScheduleFired(string pipeline, string schedule) => _rig.Request = new UnifiedTriggerRequest
    {
        Name = pipeline,
        TriggerSource = "Scheduled",
        TriggerKey = "schedule-1:fire-1",
        TriggerKeyFireTime = DateTimeOffset.UnixEpoch,
        ScheduleName = schedule,
        ScheduleId = ScheduleId,
        TenantId = RunScheduleRig.RelayedTenant,
        RunRoles = ["analyst"],
    };

    [Given("a request to run {string} that no schedule fired")]
    public void ARequestNoScheduleFired(string pipeline) => _rig.Request = new UnifiedTriggerRequest
    {
        Name = pipeline,
        TriggerSource = "Api",
        TenantId = RunScheduleRig.RelayedTenant,
        RunRoles = ["analyst"],
    };

    [When("the trigger accepts the run")]
    public async Task TheTriggerAcceptsTheRun()
    {
        var answer = await _rig.Trigger.Trigger(_rig.Request.ShouldNotBeNull(), RunScheduleRig.Scheduler(), null, TestContext.Current.CancellationToken);

        answer.IsSuccess.ShouldBeTrue(string.Concat(answer.CurrentMessage));
    }

    [Then("the run's row is written once")]
    public void TheRowIsWrittenOnce() => _rig.Accepted.Count.ShouldBe(1);

    [Then("the run's row states the schedule {string}")]
    public void TheRowStatesTheSchedule(string schedule) => _rig.Accepted.Single().Request.ScheduleName.ShouldBe(schedule);

    [Then("the run's row states no schedule")]
    public void TheRowStatesNoSchedule() => _rig.Accepted.Single().Request.ScheduleName.ShouldBeNull();
}
