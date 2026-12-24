using Fdw.Services.Abstractions;
using Reqnroll;

namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>The steps of LeftOutSchedules.feature (FDW-8360); the reconciliation steps are FireOnDemandSteps'.</summary>
[Binding]
internal sealed class LeftOutScheduleSteps
{
    // The scheduler loop's line for a schedule the pass left out (SchedulerLoopLog.PassLeftOutSchedule).
    private const int PassLeftOutScheduleEventId = 550;

    private readonly FireOnDemandState _pass;

    public LeftOutScheduleSteps(FireOnDemandState pass) => _pass = pass;

    [Given("the schedule list left out {string} of kind {string} with the code {string}")]
    public void TheListLeftOut(string name, string kind, string code) =>
        _pass.ListMessages.Add(new LeftOutListMemberMessage(new LeftOutListMember
        {
            Name = name,
            Implementation = kind,
            Code = code,
            Message = "No implementation is attached to the stored schedule",
        }));

    [Then("the pass states that it left out {string} with the code {string}")]
    public void ThePassStatesIt(string name, string code) =>
        _pass.Logged.Where(line => line.EventId == PassLeftOutScheduleEventId)
            .ShouldContain(line => line.Text.Contains($"'{name}'", StringComparison.Ordinal) && line.Text.Contains(code, StringComparison.Ordinal));

    [Then("the pass states no schedule it left out")]
    public void ThePassStatesNone() => _pass.Logged.ShouldNotContain(line => line.EventId == PassLeftOutScheduleEventId);
}
