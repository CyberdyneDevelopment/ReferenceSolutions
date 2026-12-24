using Fdw.Results;
using FdwReferenceProxy.Endpoints;
using Reqnroll;

namespace FdwReferenceSchedules.Endpoints.Tests.Scenarios;

/// <summary>The steps of SchedulesListRelay.feature (FDW-8485).</summary>
[Binding]
internal sealed class SchedulesListRelaySteps
{
    private readonly SchedulesListRelayRig _rig;
    private string _sentBody = string.Empty;

    public SchedulesListRelaySteps(SchedulesListRelayRig rig) => _rig = rig;

    [Given("the scheduler answers {int} {string} with")]
    public void TheSchedulerAnswers(int status, string contentType, string body)
    {
        _sentBody = body;
        _rig.SchedulerAnswers(status, contentType, body);
    }

    [Given("the scheduler cannot be reached")]
    public void TheSchedulerCannotBeReached() => _rig.SchedulerCannotBeReached();

    [Given("the scheduler does not answer in time")]
    public void TheSchedulerDoesNotAnswerInTime() => _rig.SchedulerDoesNotAnswerInTime();

    [When("a caller lists schedules with the query {string}")]
    public Task ACallerListsWithTheQuery(string query) => _rig.ListWith(query, TestContext.Current.CancellationToken);

    [When("a caller lists schedules with no query")]
    public Task ACallerListsWithNoQuery() => _rig.ListWith(string.Empty, TestContext.Current.CancellationToken);

    [Then("the scheduler is asked for {string}")]
    public void TheSchedulerIsAskedFor(string pathAndQuery)
    {
        _rig.AskedFor.ShouldBe("ScheduleClient");
        _rig.Seen.ShouldNotBeNull().Method.ShouldBe(HttpMethod.Get);
        _rig.Seen.RequestUri.ShouldNotBeNull().PathAndQuery.ShouldBe(pathAndQuery);
    }

    [Then("the caller is answered {int} {string} with the same body")]
    public void TheCallerIsAnswered(int status, string contentType)
    {
        _rig.Relayed.ShouldNotBeNull().IsSuccess.ShouldBeTrue();
        _rig.Caller.Response.StatusCode.ShouldBe(status);
        _rig.Caller.Response.ContentType.ShouldNotBeNull().ShouldStartWith(contentType);
        _rig.Written().ShouldBe(_sentBody);
    }

    [Then("the list is refused with the code {string}")]
    public void TheListIsRefused(string code)
    {
        var relayed = _rig.Relayed.ShouldNotBeNull();

        relayed.IsFailure.ShouldBeTrue();
        relayed.FailureReason().Code.ShouldBe(code);
    }

    [Then("nothing is written to the caller")]
    public void NothingIsWritten()
    {
        _rig.Caller.Response.HasStarted.ShouldBeFalse();
        _rig.Written().ShouldBeEmpty();
    }
}
