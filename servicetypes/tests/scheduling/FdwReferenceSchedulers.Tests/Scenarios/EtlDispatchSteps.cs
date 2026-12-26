using System.Globalization;
using Fdw.Results;
using Fdw.Services.Pipelines.Clients.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using Reqnroll;

namespace FdwReferenceSchedulers.Tests.Scenarios;

/// <summary>
/// The steps of EtlDispatchPipelineId.feature (FDW-1088, FDW-4317): what the schedule stores, a fire of the job, and what the dispatcher sent the ETL server. They
/// replace the xUnit cases this project held for the dispatcher (FDW-9523).
/// </summary>
[Binding]
internal sealed class EtlDispatchSteps(EtlDispatchState state)
{
    [Given("the schedule stores the pipeline")]
    public void TheScheduleStoresThePipeline() => state.Stores(EtlDispatchState.PipelineId).ReplaceRunRoles([]);

    [Given("the schedule stores another pipeline")]
    public void TheScheduleStoresAnotherPipeline() => state.Stores(Guid.NewGuid()).ReplaceRunRoles([]);

    [Given("the schedule stores the pipeline, to run with the roles {string}")]
    public void TheScheduleStoresThePipelineWithRoles(string roles) => state.Stores(EtlDispatchState.PipelineId).ReplaceRunRoles(Roles(roles));

    [Given("the schedule stores the pipeline, to run with the roles {string} and a timeout of {int} seconds")]
    public void TheScheduleStoresThePipelineWithRolesAndTimeout(string roles, int seconds)
    {
        var schedule = state.Stores(EtlDispatchState.PipelineId);
        schedule.TimeoutSeconds = seconds;
        schedule.ReplaceRunRoles(Roles(roles));
    }

    [Given("the schedule stores the pipeline, with the parameters")]
    public void TheScheduleStoresThePipelineWithParameters(DataTable parameters)
        => state.Stores(EtlDispatchState.PipelineId).Parameters = parameters.Rows.ToDictionary(row => row["Name"], row => (string?)row["Value"], StringComparer.Ordinal);

    [Given("the schedule's dispatch connection cannot be used because {string}")]
    public void TheDispatchConnectionCannotBeUsed(string reason) => state.Target
        .Setup(t => t.Get(It.IsAny<IScheduleImplementationConfiguration>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(GenericResult<IPipelineJobClient>.Failure(new Fdw.Messages.GenericMessage(reason)));

    [When("the job of the pipeline fires")]
    public Task TheJobFires() => Fired(EtlDispatchState.PipelineId.ToString("D"), DateTime.UtcNow, DateTime.UtcNow);

    [When("the job whose process id is {string} fires")]
    public Task TheJobWithProcessIdFires(string processId) => Fired(processId, DateTime.UtcNow, DateTime.UtcNow);

    [When("the job of the pipeline fires for the schedule {string}")]
    public Task TheJobFiresForTheSchedule(string scheduleId) => Fired(EtlDispatchState.PipelineId.ToString("D"), scheduleId, DateTime.UtcNow, DateTime.UtcNow);

    [When("the job of the pipeline fires for the fire due at {string}, {int} second(s) after it was due")]
    public Task TheJobFiresLate(string due, int seconds)
        => Fired(EtlDispatchState.PipelineId.ToString("D"), Due(due), Due(due).AddSeconds(seconds));

    [Then("the fire is accepted")]
    public void TheFireIsAccepted() => Assert.True(Assert.IsAssignableFrom<Fdw.Results.IGenericResult>(state.Answer).IsSuccess);

    [Then("the fire is refused")]
    public void TheFireIsRefused() => Assert.False(Assert.IsAssignableFrom<Fdw.Results.IGenericResult>(state.Answer).IsSuccess);

    [Then("the fire's failure says {string}")]
    public void TheFailureSays(string reason) => Assert.Contains(reason, Assert.IsAssignableFrom<Fdw.Results.IGenericResult>(state.Answer).CurrentMessage, StringComparison.Ordinal);

    [Then("the dispatcher asked for the client of the schedule it read")]
    public void TheClientOfTheReadScheduleWasAsked() => state.Target.Verify(
        t => t.Get(It.Is<IScheduleImplementationConfiguration>(s => s.Id == EtlDispatchState.ScheduleId), It.IsAny<CancellationToken>()), Times.Once);

    [Then("no schedule was read")]
    public void NoScheduleWasRead() => Assert.Empty(state.Schedules.Invocations);

    [Then("no trigger was sent")]
    public void NoTriggerWasSent() => Assert.Empty(state.Sent);

    [Then("the trigger sent states the pipeline's id, no name and the schedule's tenant")]
    public void TheTriggerStatesTheId()
    {
        var sent = Assert.Single(state.Sent);
        Assert.Equal(EtlDispatchState.PipelineId, sent.Id);
        Assert.Empty(sent.Name);
        Assert.Equal(EtlDispatchState.TenantId, sent.TenantId);
    }

    [Then("the trigger sent states the run roles {string}")]
    public void TheTriggerStatesTheRoles(string roles) => Assert.Equal(Roles(roles), Assert.Single(state.Sent).RunRoles);

    [Then("the trigger sent states the parameters")]
    public void TheTriggerStatesTheParameters(DataTable parameters)
    {
        var sent = Assert.Single(state.Sent).Parameters;
        Assert.NotNull(sent);
        Assert.Equal(
            parameters.Rows.Select(row => (row["Name"], row["Value"])),
            sent.Select(parameter => (parameter.Name, parameter.Value)).OrderBy(parameter => parameter.Name, StringComparer.Ordinal));
    }

    [Then("the trigger sent states the schedule {string}, its id and a timeout of {int} seconds")]
    public void TheTriggerStatesTheSchedule(string schedule, int seconds)
    {
        var sent = Assert.Single(state.Sent);
        Assert.Equal(schedule, sent.ScheduleName);
        Assert.Equal(EtlDispatchState.ScheduleId, sent.ScheduleId);
        Assert.Equal(seconds, sent.TimeoutSeconds);
    }

    [Then("{int} triggers were sent")]
    public void TriggersWereSent(int count) => Assert.Equal(count, state.Sent.Count);

    [Then("the first trigger's key starts with the schedule's id and its fire time is {string}")]
    public void TheFirstKeyStartsWithTheScheduleId(string due)
    {
        Assert.False(string.IsNullOrWhiteSpace(state.Sent[0].TriggerKey));
        Assert.StartsWith(EtlDispatchState.ScheduleId.ToString("D"), state.Sent[0].TriggerKey, StringComparison.Ordinal);
        Assert.Equal(new DateTimeOffset(Due(due)), state.Sent[0].TriggerKeyFireTime);
    }

    [Then("the second trigger's key is the first's")]
    public void TheSecondKeyIsTheFirsts() => Assert.Equal(state.Sent[0].TriggerKey, state.Sent[1].TriggerKey);

    [Then("the third trigger's key is not the first's")]
    public void TheThirdKeyIsNotTheFirsts() => Assert.NotEqual(state.Sent[0].TriggerKey, state.Sent[2].TriggerKey);

    private static string[] Roles(string roles) => roles.Split(", ", StringSplitOptions.RemoveEmptyEntries);

    private static DateTime Due(string due) => DateTime.Parse(due, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);

    private async Task Fired(string processId, DateTime due, DateTime now)
        => await Fired(processId, EtlDispatchState.ScheduleId.ToString("D"), due, now);

    private async Task Fired(string processId, string scheduleId, DateTime due, DateTime now)
        => state.Answer = await state.Dispatcher().ExecuteScheduledProcess(processId, scheduleId, due, now, parentExecutionId: null, cancellationToken: TestContext.Current.CancellationToken);
}
