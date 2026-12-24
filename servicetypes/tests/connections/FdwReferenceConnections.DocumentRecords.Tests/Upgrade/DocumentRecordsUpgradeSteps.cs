using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Reqnroll;

namespace FdwReferenceConnections.DocumentRecords.Tests.Upgrade;

/// <summary>
/// The steps of DocumentRecordsUpgrade.feature (FDW-9101): a scratch database in the shape of 1.8.0 holds rows, <c>FDW-9097.sql</c> is run on it as an operator runs it, the
/// publish is stood in by making the tables 1.8.0 lacks from the files under test, and the rows are read back through the real DocumentRecord connection.
/// </summary>
[Binding]
internal sealed class DocumentRecordsUpgradeSteps : IDisposable
{
    private const string Pending = "a scenario step ran before its Given";

    private static readonly string[] ChangedTables =
    [
        "doc.WorkflowStageDefinition",
        "doc.DocumentTypeDefinition",
        "doc.AttributeDefinition",
        "doc.RequirementRuleDefinition",
        "doc.RecordRequirement",
        "doc.ReminderEntry",
    ];

    private string? _server;
    private string? _current;
    private UpgradeDocumentRecordsDb? _database;
    private UpgradeDocumentRecordsDb? _fresh;
    private MsSqlDocumentRecordConnection? _connection;
    private ScriptRun? _run;
    private IReadOnlyList<string>? _noted;
    private Guid _tenant;
    private Guid _organization;
    private Guid _requirement;

    private UpgradeDocumentRecordsDb Database => _database ?? throw new InvalidOperationException(Pending);

    private MsSqlDocumentRecordConnection Connection => _connection ??= Database.Connect();

    [Given("a DocumentRecordsDb in the shape of 1.8.0 and a tenant of its own")]
    public async Task AReleaseDatabase()
    {
        var (server, current, release180) = UpgradeDocumentRecordsDb.Require();
        _server = server;
        _current = current;
        _database = await UpgradeDocumentRecordsDb.Build(server, release180).ConfigureAwait(false);
        _tenant = Guid.CreateVersion7();
        _organization = Guid.CreateVersion7();

        // A folder that is not 1.8.0 would make every proof below meaningless, so the database says it is the old shape before anything else runs.
        (await Database.Scalar("SELECT COL_LENGTH(N'doc.AttributeDefinition', N'Required')").ConfigureAwait(false)).ShouldBe(DBNull.Value, $"{UpgradeDocumentRecordsDb.Ddl180Variable} does not hold the shape of 1.8.0");
    }

    [Given("the 1.8.0 database holds the attributes")]
    public async Task HoldsAttributes(DataTable table)
    {
        foreach (var row in table.Rows)
            await Database.Insert(
                "INSERT doc.AttributeDefinition (Id, Code, TenantId, Locked, Name, DataType, AppliesTo) VALUES (@Id, @Code, @TenantId, 0, @Name, @DataType, @AppliesTo)",
                ("@Id", Guid.CreateVersion7()),
                ("@Code", row["Code"]),
                ("@TenantId", _tenant),
                ("@Name", row["Name"]),
                ("@DataType", row["DataType"]),
                ("@AppliesTo", row["AppliesTo"])).ConfigureAwait(false);
    }

    [Given("the 1.8.0 database holds the requirement rules")]
    public async Task HoldsRequirementRules(DataTable table)
    {
        foreach (var row in table.Rows)
            await Database.Insert(
                "INSERT doc.RequirementRuleDefinition (Id, Code, TenantId, Locked, RecordKind, ExpectedDocumentType) VALUES (@Id, @Code, @TenantId, 0, @RecordKind, @ExpectedDocumentType)",
                ("@Id", Guid.CreateVersion7()),
                ("@Code", row["Code"]),
                ("@TenantId", _tenant),
                ("@RecordKind", row["RecordKind"]),
                ("@ExpectedDocumentType", row["ExpectedDocumentType"])).ConfigureAwait(false);
    }

    [Given("the 1.8.0 database holds the document types")]
    public async Task HoldsDocumentTypes(DataTable table)
    {
        foreach (var row in table.Rows)
            await Database.Insert(
                "INSERT doc.DocumentTypeDefinition (Id, Code, TenantId, Locked, Name) VALUES (@Id, @Code, @TenantId, 0, @Name)",
                ("@Id", Guid.CreateVersion7()),
                ("@Code", row["Code"]),
                ("@TenantId", _tenant),
                ("@Name", row["Name"])).ConfigureAwait(false);
    }

    [Given("the 1.8.0 database holds the workflow stages")]
    public async Task HoldsWorkflowStages(DataTable table)
    {
        foreach (var row in table.Rows)
            await Database.Insert(
                "INSERT doc.WorkflowStageDefinition (Id, Code, TenantId, Locked, Name, DocumentType, StageOrder) VALUES (@Id, @Code, @TenantId, 0, @Name, @DocumentType, @StageOrder)",
                ("@Id", Guid.CreateVersion7()),
                ("@Code", row["Code"]),
                ("@TenantId", _tenant),
                ("@Name", row["Name"]),
                ("@DocumentType", row["DocumentType"]),
                ("@StageOrder", int.Parse(row["StageOrder"], CultureInfo.InvariantCulture))).ConfigureAwait(false);
    }

    [Given("the 1.8.0 database holds a requirement of an organization")]
    public async Task HoldsARequirement()
    {
        var record = Guid.CreateVersion7();
        _requirement = Guid.CreateVersion7();
        await Database.Insert(
            "INSERT doc.RecordNode (Id, OrganizationId, Kind, Name) VALUES (@Id, @OrganizationId, N'Pole', N'Pole 7')",
            ("@Id", record),
            ("@OrganizationId", _organization)).ConfigureAwait(false);
        await Database.Insert(
            "INSERT doc.RecordRequirement (Id, OrganizationId, RecordId, ExpectedDocumentType) VALUES (@Id, @OrganizationId, @RecordId, N'Title')",
            ("@Id", _requirement),
            ("@OrganizationId", _organization),
            ("@RecordId", record)).ConfigureAwait(false);
    }

    [Given("the 1.8.0 database holds a reminder about that requirement")]
    public async Task HoldsAReminder() =>
        await Database.Insert(
            "INSERT doc.ReminderEntry (Id, OrganizationId, RequirementId, SentAt, Recipient) VALUES (@Id, @OrganizationId, @RequirementId, @SentAt, N'clerk@example.test')",
            ("@Id", Guid.CreateVersion7()),
            ("@OrganizationId", _organization),
            ("@RequirementId", _requirement),
            ("@SentAt", DateTimeOffset.Parse("2026-12-03T09:00:00+00:00", CultureInfo.InvariantCulture))).ConfigureAwait(false);

    [Given("the database is noted")]
    [When("the database is noted")]
    public async Task Noted() => _noted = await Database.Snapshot().ConfigureAwait(false);

    [When("FDW-9097.sql runs")]
    [When("FDW-9097.sql runs again")]
    public async Task ScriptRuns() =>
        _run = await Database.RunScript(UpgradeDocumentRecordsDb.ScriptPath(_current ?? throw new InvalidOperationException(Pending))).ConfigureAwait(false);

    [When("the publish adds the tables 1.8.0 lacks")]
    public async Task PublishAdds() =>
        await Database.AddTables(_current ?? throw new InvalidOperationException(Pending), onlyMissing: true).ConfigureAwait(false);

    [When("the operator exports and deletes the rows the refusal names")]
    public async Task OperatorDeletes() =>
        await Database.Exec("DELETE FROM doc.ReminderEntry; DELETE FROM doc.RecordRequirement;").ConfigureAwait(false);

    [Then("the script upgraded the database")]
    public void Upgraded()
    {
        var run = _run ?? throw new InvalidOperationException(Pending);
        run.Refusal.ShouldBeNull("the script stopped");
        string.Join('\n', run.Messages).ShouldContain("FDW-9097: upgraded.");
    }

    [Then(@"^the script printed ""([^""]*)""$")]
    public void Printed(string text) =>
        string.Join('\n', (_run ?? throw new InvalidOperationException(Pending)).Messages).ShouldContain(text);

    [Then(@"^the script refused, saying ""([^""]*)""$")]
    public void Refused(string text) =>
        (_run ?? throw new InvalidOperationException(Pending)).Refusal.ShouldNotBeNull("the script did not stop").ShouldContain(text);

    [Then(@"^SQL Server refuses the statement of 1\.8\.0 that (saves a requirement|records a reminder|lists reminders) with error (\d+)$")]
    public async Task Release180Refused(string words, int error) =>
        (await Database.ErrorNumberOf(Release180Statements.ByWords[words]).ConfigureAwait(false)).ShouldBe(error, $"the statement of 1.8.0 that {words}");

    [Then(@"^the statement of 1\.8\.0 that (reads attributes|reads requirements) still runs$")]
    public async Task Release180Runs(string words) =>
        (await Database.ErrorNumberOf(Release180Statements.ByWords[words]).ConfigureAwait(false)).ShouldBeNull($"the statement of 1.8.0 that {words}");

    [Then("the database is as it was when it was noted")]
    public async Task AsNoted() =>
        (await Database.Snapshot().ConfigureAwait(false)).ShouldBe(_noted ?? throw new InvalidOperationException(Pending));

    [Then(@"^the tenant reads the (attribute|requirement rule|document type|workflow stage) ""([^""]*)"" with$")]
    public async Task Reads(string words, string code, DataTable table)
    {
        var read = UpgradeRead.ByWords[words];
        var stored = (await read.Read(Connection, _tenant, TestContext.Current.CancellationToken).ConfigureAwait(false)).Where(definition => string.Equals(definition.Code, code, StringComparison.Ordinal)).ToList();
        stored.Count.ShouldBe(1, $"the tenant reads {stored.Count} {words} definitions of code '{code}'");

        var described = read.Describe(stored[0]);
        var expected = table.Rows[0];
        foreach (var column in table.Header)
        {
            described.ShouldContainKey(column);
            described[column].ShouldBe(expected[column], $"the column {column} of the {words} '{code}'");
        }
    }

    [Then("the six tables the script changes have the columns and constraints of a database built from the new files")]
    public async Task ShapeOfANewBuild()
    {
        _fresh = await UpgradeDocumentRecordsDb.Build(_server ?? throw new InvalidOperationException(Pending), _current ?? throw new InvalidOperationException(Pending)).ConfigureAwait(false);
        foreach (var table in ChangedTables)
            (await Database.Shape(table).ConfigureAwait(false)).ShouldBe(await _fresh.Shape(table).ConfigureAwait(false), $"the shape of {table} after the script");
    }

    /// <summary>Drops the scratch databases a scenario made, whether it passed or not.</summary>
    /// <returns>A task that ends when they are dropped.</returns>
    [AfterScenario("upgrade")]
    public async Task DropTheDatabases()
    {
        _connection?.Dispose();
        _connection = null;
        if (_fresh is { } fresh)
            await fresh.Drop().ConfigureAwait(false);

        if (_database is { } database)
            await database.Drop().ConfigureAwait(false);
    }

    public void Dispose() => _connection?.Dispose();
}
