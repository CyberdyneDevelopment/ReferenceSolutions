using System.Globalization;
using System.Net;
using System.Text;
using FastEndpoints;
using Fdw.Services.Scheduling.Clients;
using Fdw.Services.Scheduling.Clients.Abstractions;
using FdwReferenceProxy.Endpoints;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;

namespace FdwReferenceSchedules.Endpoints.Tests.Scenarios;

/// <summary>
/// The steps of ScheduleReadThroughTheApi.feature (FDW-8584): the API host's proxy endpoints over the real typed schedule client, whose scheduler is a handler
/// that answers the JSON the scheduler host sends.
/// </summary>
[Binding]
internal sealed class ScheduleReadThroughTheApiSteps
{
    private string _schedulerAnswer = string.Empty;
    private ScheduleInfoDto? _answered;

    [Given("the scheduler states the schedule {string} with the event {string} and no one-time date")]
    public void TheSchedulerStatesAnEvent(string name, string eventName) => _schedulerAnswer = Json(name, $"\"{eventName}\"", "null");

    [Given("the scheduler states the schedule {string} with no event and the one-time date {string}")]
    public void TheSchedulerStatesADate(string name, string at) => _schedulerAnswer = Json(name, "null", $"\"{at}\"");

    [Given("the scheduler states the schedule {string} with no event and no one-time date")]
    public void TheSchedulerStatesNeither(string name) => _schedulerAnswer = Json(name, "null", "null");

    [When("a caller asks the API host for the single read of {string}")]
    public async Task TheSingleRead(string name)
    {
        var endpoint = Factory.Create<GetScheduleProxyEndpoint>(Client(), NullLogger<GetScheduleProxyEndpoint>.Instance);
        await endpoint.HandleAsync(new ScheduleNameProxyRequest { Name = name }, TestContext.Current.CancellationToken);
        _answered = endpoint.Response;
    }

    [When("a caller asks the API host for the toggle of {string}")]
    public async Task TheToggle(string name)
    {
        var endpoint = Factory.Create<ToggleScheduleProxyEndpoint>(Client(), NullLogger<ToggleScheduleProxyEndpoint>.Instance);
        await endpoint.HandleAsync(new ScheduleNameProxyRequest { Name = name }, TestContext.Current.CancellationToken);
        _answered = endpoint.Response;
    }

    [Then("the API host answers the schedule with the event {string}")]
    public void AnswersTheEvent(string eventName) => _answered.ShouldNotBeNull().EventName.ShouldBe(eventName);

    [Then("the API host answers the schedule with no event")]
    public void AnswersNoEvent() => _answered.ShouldNotBeNull().EventName.ShouldBeNull();

    [Then("the API host answers the schedule with the one-time date {string}")]
    public void AnswersTheDate(string at) =>
        _answered.ShouldNotBeNull().OneTimeDateTime.ShouldBe(DateTimeOffset.Parse(at, CultureInfo.InvariantCulture));

    [Then("the API host answers the schedule with no one-time date")]
    public void AnswersNoDate() => _answered.ShouldNotBeNull().OneTimeDateTime.ShouldBeNull();

    // The typed client the API host uses, over a scheduler that answers every call with the schedule the scenario stated.
    private ScheduleHttpClient Client() => new(
        new HttpClient(new Scheduler(_schedulerAnswer), disposeHandler: true) { BaseAddress = new Uri("http://scheduler.test/api/v1/") },
        NullLogger<ScheduleHttpClient>.Instance);

    private static string Json(string name, string eventName, string oneTimeDateTime) =>
        $"{{\"id\":\"0b4f3c55-6d1f-4a5e-9c2e-3f5c1a7e2d10\",\"name\":\"{name}\",\"pipelineName\":\"Usgs\",\"pipelineId\":\"0b4f3c55-6d1f-4a5e-9c2e-3f5c1a7e2d11\","
        + $"\"schedulerType\":\"Event\",\"timeZoneId\":\"UTC\",\"missedFireRule\":\"Skip\",\"isEnabled\":true,\"eventName\":{eventName},\"oneTimeDateTime\":{oneTimeDateTime}}}";

    private sealed class Scheduler(string answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer, Encoding.UTF8, "application/json") });
    }
}
