using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;
using Reqnroll;

namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>
/// The steps of CronTimeZone.feature (FDW-8150). A schedule stated with a time zone is put in <see cref="ScheduleKindsState"/>; the create and update
/// translations and the refusal's code are ScheduleKindsSteps'.
/// </summary>
[Binding]
internal sealed class CronTimeZoneSteps
{
    private readonly ScheduleKindsState _state;

    public CronTimeZoneSteps(ScheduleKindsState state) => _state = state;

    [Given("a {string} schedule {string} in the time zone {string} to create")]
    public void AScheduleInATimeZone(string kind, string name, string timeZoneId)
    {
        var schedule = new Mock<IGenericSchedule>();
        schedule.SetupGet(s => s.ScheduleId).Returns(name);
        schedule.SetupGet(s => s.ScheduleName).Returns(name);
        schedule.SetupGet(s => s.ProcessId).Returns("0b4f3c55-6d1f-4a5e-9c2e-3f5c1a7e2d10");
        schedule.SetupGet(s => s.TriggerType).Returns(kind);
        schedule.SetupGet(s => s.CronExpression).Returns("0 0 2 * * ?");
        schedule.SetupGet(s => s.TimeZoneId).Returns(timeZoneId);
        schedule.SetupGet(s => s.IsActive).Returns(true);
        _state.Schedule = schedule.Object;
    }

    [Then("the refusal says {string}")]
    public void TheRefusalSays(string text)
        => _state.Translated.ShouldNotBeNull().FailureReason().Message.ShouldContain(text, Case.Sensitive);
}
