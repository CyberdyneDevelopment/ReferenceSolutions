using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Documents.Records.Abstractions.Results;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Rows;
using FdwReferenceConnections.DocumentRecords.Tests.Scenarios;
using Reqnroll;

namespace FdwReferenceConnections.DocumentRecords.Tests.Requirements;

/// <summary>
/// The steps of DocumentRequirementReads.feature (FDW-9096): requirements and reminders are saved through the DocumentRecord connection to a real SQL Server and listed
/// back through the same connection. A requirement is named in a scenario by a key; the key is what a listing is written as.
/// </summary>
[Binding]
internal sealed class DocumentRequirementReadSteps
{
    private const string Pending = "a scenario step ran before its Given";

    private readonly Dictionary<Guid, string> _keys = [];
    private readonly Dictionary<Guid, Guid> _firstRequirement = [];
    private readonly Dictionary<Guid, long> _revisions = [];
    private readonly Dictionary<Guid, Guid> _records = [];
    private MsSqlDocumentRecordConnection? _connection;
    private Guid _first;
    private Guid _second;
    private IReadOnlyList<string> _listed = [];
    private IGenericResult? _refusal;

    private MsSqlDocumentRecordConnection Connection => _connection ?? throw new InvalidOperationException(Pending);

    [Given("a DocumentRecordsDb on SQL Server for the requirement reads and two organizations of their own")]
    public async Task ADatabase()
    {
        ScratchDocumentRecordsDb.Require();
        _connection = ScratchDocumentRecordsDb.Connect();
        _first = Guid.CreateVersion7();
        _second = Guid.CreateVersion7();
        foreach (var organization in new[] { _first, _second })
        {
            var started = await Connection.Execute<IOrganizationRevision>(new StartOrganizationRevisionCommand(organization, Guid.CreateVersion7()), CancellationToken.None).ConfigureAwait(false);
            started.IsSuccess.ShouldBeTrue(started.CurrentMessage);
            var record = Guid.CreateVersion7();
            var node = await Connection.Execute<long>(
                new SaveRecordNodeCommand(organization, new RecordNodeRow(record, organization, "Pole", null, "Pole 12"), started.Value.ShouldNotBeNull().Revision), CancellationToken.None).ConfigureAwait(false);
            node.IsSuccess.ShouldBeTrue(node.CurrentMessage);
            _records[organization] = record;
            _revisions[organization] = node.Value;
        }
    }

    [Given("the first organization holds the requirements")]
    public async Task FirstHolds(DataTable table)
    {
        foreach (var row in table.Rows)
            await SaveRequirement(_first, row["Key"], row["Status"], row["Due"].Length == 0 ? null : DateOnly.Parse(row["Due"], CultureInfo.InvariantCulture)).ConfigureAwait(false);
    }

    [Given("the second organization holds the requirement {string} with the status {string}")]
    public async Task SecondHolds(string key, string status) => await SaveRequirement(_second, key, status, null).ConfigureAwait(false);

    [Given("the first organization holds the reminders")]
    public async Task FirstHoldsReminders(DataTable table)
    {
        foreach (var row in table.Rows)
            await Record(_first, row["Key"], row["SentAt"]).ConfigureAwait(false);
    }

    [Given("the second organization holds a reminder {string} sent at {string}")]
    public async Task SecondHoldsReminder(string key, string sentAt) => await Record(_second, key, sentAt).ConfigureAwait(false);

    [When("the first organization lists its requirements by the status {string}")]
    public async Task ListFirstByStatus(string status) => await ListByStatus(_first, status).ConfigureAwait(false);

    [When("the second organization lists its requirements by the status {string}")]
    public async Task ListSecondByStatus(string status) => await ListByStatus(_second, status).ConfigureAwait(false);

    [When("the first organization lists its requirements by no status")]
    public async Task ListFirstByNoStatus() => await ListByStatus(_first, null).ConfigureAwait(false);

    [When("the first organization lists its requirements with the statuses {string} skipping {int} and taking {int}")]
    public async Task ListPaged(string statuses, int skip, int take) =>
        await ListOrganization(new ListOrganizationRequirementsCommand(_first, Split(statuses), null, skip, take)).ConfigureAwait(false);

    [When("the first organization lists its requirements with the statuses {string} due on or before {string} skipping {int} and taking {int}")]
    public async Task ListDue(string statuses, string due, int skip, int take) =>
        await ListOrganization(new ListOrganizationRequirementsCommand(_first, Split(statuses), DateOnly.Parse(due, CultureInfo.InvariantCulture), skip, take)).ConfigureAwait(false);

    [When("the first organization lists its latest reminders skipping {int} and taking {int}")]
    public async Task ListFirstReminders(int skip, int take) => await ListReminders(_first, skip, take).ConfigureAwait(false);

    [When("the second organization lists its latest reminders skipping {int} and taking {int}")]
    public async Task ListSecondReminders(int skip, int take) => await ListReminders(_second, skip, take).ConfigureAwait(false);

    [Then("the listed requirements are {string}")]
    [Then("the listed reminders are {string}")]
    public void Listed(string keys)
    {
        _refusal.ShouldBeNull(_refusal?.CurrentMessage);
        _listed.ShouldBe(Split(keys));
    }

    [Then("the listing is refused as DocumentRecordCommandRefused")]
    public void Refused()
    {
        _refusal.ShouldNotBeNull();
        _refusal.Code.ShouldBeSameAs(DocumentRecordResultCodes.ByName("DocumentRecordCommandRefused"));
    }

    private static string[] Split(string list) => list.Length == 0 ? [] : list.Split(',');

    private async Task SaveRequirement(Guid organization, string key, string status, DateOnly? due)
    {
        var id = Guid.CreateVersion7();
        var saved = await Connection.Execute<long>(
            new SaveRecordRequirementCommand(
                organization,
                new RecordRequirementRow(id, _records[organization], "Permit", null, null, status, due is { } day ? new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null),
                _revisions[organization]),
            CancellationToken.None).ConfigureAwait(false);
        saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
        _revisions[organization] = saved.Value;
        _keys[id] = key;
        _firstRequirement.TryAdd(organization, id);
    }

    private async Task Record(Guid organization, string key, string sentAt)
    {
        // A reminder is about a requirement; an organization that holds none states that failure rather than a guessed subject.
        var requirement = _firstRequirement.TryGetValue(organization, out var held) ? held : throw new InvalidOperationException("the organization holds no requirement for a reminder to be about");
        var recorded = await Connection.Execute<bool>(
            new RecordReminderCommand(
                organization,
                new ReminderEntryRow(Guid.CreateVersion7(), requirement, null, null, key, "First", "Email", ["clerk@example.org"], DateTimeOffset.Parse(sentAt, CultureInfo.InvariantCulture), true, null)),
            CancellationToken.None).ConfigureAwait(false);
        recorded.IsSuccess.ShouldBeTrue(recorded.CurrentMessage);
        recorded.Value.ShouldBeTrue();
    }

    private async Task ListByStatus(Guid organization, string? status)
    {
        var read = await Connection.Execute<IReadOnlyList<IRecordRequirement>>(new ListRequirementsByStatusCommand(organization, status), CancellationToken.None).ConfigureAwait(false);
        Keep(read, found => _keys[found.Id]);
    }

    private async Task ListOrganization(ListOrganizationRequirementsCommand command)
    {
        var read = await Connection.Execute<IReadOnlyList<IRecordRequirement>>(command, CancellationToken.None).ConfigureAwait(false);
        Keep(read, found => _keys[found.Id]);
    }

    private async Task ListReminders(Guid organization, int skip, int take)
    {
        var read = await Connection.Execute<IReadOnlyList<IReminderEntry>>(new ListLatestRemindersCommand(organization, skip, take), CancellationToken.None).ConfigureAwait(false);
        Keep(read, found => found.RuleName);
    }

    private void Keep<T>(IGenericResult<IReadOnlyList<T>> read, Func<T, string> key)
    {
        _refusal = read.IsFailure ? read : null;
        _listed = read.IsSuccess ? [.. read.Value.ShouldNotBeNull().Select(key)] : [];
    }
}
