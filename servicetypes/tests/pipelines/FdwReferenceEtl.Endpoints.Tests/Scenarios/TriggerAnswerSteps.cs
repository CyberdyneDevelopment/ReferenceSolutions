using Fdw.Results;
using FdwReferenceEtlJobs.Endpoints;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Microsoft.AspNetCore.Http;
using Reqnroll;

namespace FdwReferenceEtl.Endpoints.Tests.Scenarios;

/// <summary>
/// The steps that check what the trigger answered, for ManualTriggerTenant.feature and RelayedTriggerTenant.feature (FDW-8428, FDW-7410, FDW-8673). They replace
/// xUnit cases this project held for the trigger (FDW-9523).
/// </summary>
[Binding]
internal sealed class TriggerAnswerSteps(TriggerAnswer trigger, RigAccessor accessor)
{
    [Then("no view is left open")]
    public void NoViewIsLeftOpen() => Assert.Null(accessor.Current);

    [Then("the run is accepted")]
    public void TheRunIsAccepted() => Assert.True(Answer().IsSuccess, Answer().CurrentMessage);

    [Then("the run is refused")]
    public void TheRunIsRefused() => Assert.False(Answer().IsSuccess);

    [Then("the run is refused with the code {string}")]
    public void TheRunIsRefusedWithTheCode(string code)
    {
        TheRunIsRefused();
        Assert.Equal(code, Answer().FirstFailureMessage()?.Code);
    }

    [Then("the run is refused, answered with the HTTP status {int} and the code {string}")]
    public void TheRunIsRefusedAnsweredWith(int status, string code)
    {
        TheRunIsRefused();
        var (answered, problem) = ResultHttpStatusMapper.Map(Answer(), new DefaultHttpContext());
        Assert.Equal(status, answered);
        Assert.Equal<object?>(code, problem.Extensions["code"]);
    }

    [Then("the run is refused with the message {string}")]
    public void TheRunIsRefusedWithTheMessage(string text)
    {
        TheRunIsRefused();
        Assert.Contains(Answer().Messages, message => string.Equals(message.Message, text, StringComparison.Ordinal));
    }

    [Then("the run is refused with a message holding {string}")]
    public void TheRunIsRefusedWithAMessageHolding(string text)
    {
        TheRunIsRefused();
        Assert.Contains(Answer().Messages, message => message.Message.Contains(text, StringComparison.Ordinal));
    }

    private IGenericResult<UnifiedTriggerResponse> Answer() => Assert.IsAssignableFrom<IGenericResult<UnifiedTriggerResponse>>(trigger.Answer);
}
