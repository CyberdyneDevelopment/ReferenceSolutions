using Reqnroll;

namespace FdwReferenceWorkspaces.Endpoints.Tests.Steps;

/// <summary>
/// The one binding of the status and refusal steps of the workspace route scenarios (FDW-9140). NoteDiscussion, WorkspacePromotionRoutes and MapSummaryRoute
/// all check the answer the same way, so each step text matches exactly one binding.
/// </summary>
[Binding]
internal sealed class HostAnswerSteps(HostAnswer hostAnswer)
{
    [Then("the host answers {int}")]
    public void Answers(int status) => ((int)hostAnswer.Response.ShouldNotBeNull().StatusCode).ShouldBe(status, hostAnswer.Body);

    [Then("the refusal is {string}")]
    public void Refused(string number) => hostAnswer.Body.ShouldContain($"Workspaces-{number}", customMessage: hostAnswer.Body);
}
