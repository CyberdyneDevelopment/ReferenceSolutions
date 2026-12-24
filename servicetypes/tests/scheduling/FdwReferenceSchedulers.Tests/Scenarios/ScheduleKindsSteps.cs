using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;
using FdwReferenceSchedulers.Quartz.Translators;
using Reqnroll;

namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>
/// The steps of ScheduleKinds.feature (FDW-8373). The reconciliation steps are FireOnDemandSteps', which share FireOnDemandState; the
/// ones here are the refusal of a pass and the create and update translations.
/// </summary>
[Binding]
internal sealed class ScheduleKindsSteps
{
    private readonly FireOnDemandState _pass;
    private readonly ScheduleKindsState _state;

    public ScheduleKindsSteps(FireOnDemandState pass, ScheduleKindsState state)
    {
        _pass = pass;
        _state = state;
    }

    [Then("the pass refuses {string} with the code {string}")]
    public void ThePassRefuses(string name, string code)
    {
        // The pass completes (the reconciliation step asserts it) and says why it left the schedule out through the refusal's logged message.
        var refusal = _pass.Logged.SingleOrDefault(m => m.Code == code && m.Text.Contains($"'{name}'", StringComparison.Ordinal));
        refusal.ShouldNotBeNull($"the pass logged no {code} refusal of '{name}'");
    }

    [Then("the engine is not asked to store {string}")]
    public void TheEngineIsNotAskedToStore(string name) =>
        _pass.EngineCalls.ShouldNotContain(call => call.StartsWith($"store {name} ", StringComparison.Ordinal));

    [Then("the engine is asked to delete {string}")]
    public void TheEngineIsAskedToDelete(string name) => _pass.EngineCalls.ShouldContain($"delete {name}");

    [Given("a {string} schedule {string} to create")]
    public void AScheduleToCreate(string kind, string name)
    {
        var schedule = new Mock<IGenericSchedule>();
        schedule.SetupGet(s => s.ScheduleId).Returns(name);
        schedule.SetupGet(s => s.ScheduleName).Returns(name);
        schedule.SetupGet(s => s.ProcessId).Returns("0b4f3c55-6d1f-4a5e-9c2e-3f5c1a7e2d10");
        schedule.SetupGet(s => s.TriggerType).Returns(kind);
        schedule.SetupGet(s => s.CronExpression).Returns("0 0 2 * * ?");
        schedule.SetupGet(s => s.IntervalSeconds).Returns(60);
        schedule.SetupGet(s => s.ExecuteAtUtc).Returns(new DateTime(2099, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        schedule.SetupGet(s => s.TimeZoneId).Returns("UTC");
        schedule.SetupGet(s => s.IsActive).Returns(true);
        _state.Schedule = schedule.Object;
    }

    [When("the engine is asked to create it")]
    public async Task TheEngineIsAskedToCreate() =>
        _state.Translated = await new QuartzCreateScheduleTranslator()
            .Translate(new CreateScheduleCommand(_state.Schedule.ShouldNotBeNull(), "PlatformConfiguration", "sched", "Schedule"), TestContext.Current.CancellationToken);

    [When("the engine is asked to update it")]
    public async Task TheEngineIsAskedToUpdate() =>
        _state.Translated = await new QuartzUpdateScheduleTranslator()
            .Translate(new UpdateScheduleCommand(_state.Schedule.ShouldNotBeNull(), "PlatformConfiguration", "sched", "Schedule"), TestContext.Current.CancellationToken);

    [Then("the creation is accepted")]
    public void TheCreationIsAccepted() => _state.Translated.ShouldNotBeNull().IsSuccess.ShouldBeTrue();

    [Then("the creation is refused with the code {string}")]
    public void TheCreationIsRefused(string code)
    {
        var answer = _state.Translated.ShouldNotBeNull();

        answer.IsSuccess.ShouldBeFalse();
        answer.FailureReason().Code.ShouldBe(code);
    }

    [Then("the refusal states the kinds {string}")]
    public void TheRefusalStatesTheKinds(string kinds)
    {
        var text = _state.Translated.ShouldNotBeNull().FailureReason().Message;

        foreach (var kind in kinds.Split(", "))
        {
            text.ShouldContain(kind);
        }
    }
}
