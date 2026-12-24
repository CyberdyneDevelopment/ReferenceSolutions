using System.Text.Json;
using Fdw.Documents.Records.Abstractions;
using FdwReferenceConnections.DocumentRecords.Tests.Scenarios;
using Reqnroll;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>
/// The steps of DocumentRecordRoutesOverAConnection.feature (FDW-9062): the routes of the real closures, served as a host serves them, over the framework's store on the
/// DocumentRecord connection to a real SQL Server. What a scenario holds, it holds through the store's own seams (what a host's own services write), never by SQL; what a
/// route answers is read from the answer, and the steps shared with DocumentRecordRoutes.feature read the answer the session holds.
/// </summary>
[Binding]
public sealed class ConnectionRoutesSteps(RoutesSession session)
{
    private readonly Guid _tenant = Guid.CreateVersion7();
    private readonly Guid _organization = Guid.CreateVersion7();
    private IDocumentRecordStore? _store;
    private long _revision;
    private DateTimeOffset _clock = DateTimeOffset.Parse("2026-12-03T09:00:00+00:00", System.Globalization.CultureInfo.InvariantCulture);

    private IDocumentRecordStore Store => _store ?? throw new InvalidOperationException("a scenario step ran before its Given");

    [Given("a host serving the document record routes over a DocumentRecordsDb on SQL Server, with {string} who may read and write and {string} who may only read")]
    public async Task Hosted(string writer, string reader)
    {
        ScratchDocumentRecordsDb.Require();
        var stores = new ConnectionRecordStores(ScratchDocumentRecordsDb.Connect(), _organization, _tenant);
        var found = await stores.For(_organization, TestContext.Current.CancellationToken);
        found.IsSuccess.ShouldBeTrue(found.CurrentMessage);
        _store = found.Value.ShouldNotBeNull();
        session.AddPeople(writer, reader);
        await session.Start(stores, _organization);
    }

    [Given("the connection holds the requirement {string} Open and the requirement {string} Satisfied")]
    public async Task TwoRequirements(string open, string satisfied)
    {
        await Hold(open, "Open");
        await Hold(satisfied, "Satisfied");
    }

    [Given("the connection holds the requirement {string} Open")]
    public Task OneRequirement(string open) => Hold(open, "Open");

    [Given("the connection holds the reminder {string} sent for the requirement {string} to {string}")]
    public async Task ReminderForARequirement(string reminder, string requirement, string recipient)
    {
        await Hold(requirement, "Open");
        await Remind(new StatedReminder(Guid.CreateVersion7(), session.RequirementId(requirement), null, reminder, [recipient], Tick()));
    }

    [Given("the connection holds the reminders {string} then {string} then {string} sent for the requirement {string}")]
    public async Task ThreeReminders(string first, string second, string third, string requirement)
    {
        await Hold(requirement, "Open");
        foreach (var reminder in new[] { first, second, third })
            await Remind(new StatedReminder(Guid.CreateVersion7(), session.RequirementId(requirement), null, reminder, ["bob@acme.test"], Tick()));
    }

    [Given("the connection holds the reminder {string} sent for the document {string}")]
    public async Task ReminderForADocument(string reminder, string document)
    {
        var saved = await Store.Records.Save(
            _organization, new StatedDocument(session.DocumentId(document), _organization, "Contract", document, "Received", null, Tick(), null), await Revision(),
            TestContext.Current.CancellationToken);
        saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
        _revision = saved.Value;
        await Remind(new StatedReminder(Guid.CreateVersion7(), null, session.DocumentId(document), reminder, ["bob@acme.test"], Tick()));
    }

    [Given("the connection holds the document {string} of the type {string}, in the state {string}")]
    public async Task HoldsADocument(string title, string documentType, string state)
    {
        var saved = await Store.Records.Save(
            _organization, new StatedDocument(session.DocumentId(title), _organization, documentType, title, state, null, Tick(), null), await Revision(),
            TestContext.Current.CancellationToken);
        saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
        _revision = saved.Value;
    }

    [When("{string} reads the document {string} of an organization the host holds no store for")]
    public Task ReadDocumentOfOtherOrganization(string user, string title) =>
        session.SendTo(Guid.CreateVersion7(), user, HttpMethod.Get, $"documents/{session.DocumentId(title):D}", null);

    [When("{string} removes the workflow {string} that the definitions list at the organization")]
    public async Task RemoveListed(string user, string workflow)
    {
        await session.Send(user, HttpMethod.Get, "definitions/Workflow", null);
        using var listed = JsonDocument.Parse(session.Body);
        var id = listed.RootElement.GetProperty("definitions").EnumerateArray()
            .Select(entry => entry.GetProperty("definition"))
            .Single(definition => definition.GetProperty("code").GetString() == workflow)
            .GetProperty("id").GetGuid();
        await session.Send(user, HttpMethod.Delete, $"definitions/Workflow/{id:D}", null);
    }

    [When("{string} reads the requirements of an organization the host holds no store for")]
    public Task ReadOtherOrganization(string user) => session.SendTo(Guid.CreateVersion7(), user, HttpMethod.Get, "requirements", null);

    private async Task Hold(string requirement, string status)
    {
        var node = Guid.CreateVersion7();
        var saved = await Store.Tree.Save(_organization, new StatedNode(node, _organization, "Pole", null, requirement), await Revision(), TestContext.Current.CancellationToken);
        saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
        var held = await Store.Requirements.Save(
            _organization, new StatedRequirement(session.RequirementId(requirement), node, requirement, status), saved.Value, TestContext.Current.CancellationToken);
        held.IsSuccess.ShouldBeTrue(held.CurrentMessage);
        _revision = held.Value;
    }

    private async Task Remind(StatedReminder reminder)
    {
        var recorded = await Store.Reminders.Record(_organization, reminder, TestContext.Current.CancellationToken);
        recorded.IsSuccess.ShouldBeTrue(recorded.CurrentMessage);
    }

    private async Task<long> Revision()
    {
        if (_revision != 0)
            return _revision;

        var started = await Store.Revisions.Start(_organization, TestContext.Current.CancellationToken);
        started.IsSuccess.ShouldBeTrue(started.CurrentMessage);
        return _revision = started.Value.ShouldNotBeNull().Revision;
    }

    private DateTimeOffset Tick() => _clock = _clock.AddMinutes(1);
}
