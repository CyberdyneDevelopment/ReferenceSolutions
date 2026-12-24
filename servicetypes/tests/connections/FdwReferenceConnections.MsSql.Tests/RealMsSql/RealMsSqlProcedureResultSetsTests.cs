using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.MsSql.Tests.RealMsSql;

/// <summary>
/// FDW-7403: the rows a stored procedure answers through <see cref="MsSqlConnection"/> are those of EVERY result set. The claim procedures answer the lapsed claims they deleted in a second
/// set (after the renewals, the claim states or the promotions of the first); the connection read only the first, so the lapsed rows were deleted and never handed to the recovery of half-done
/// runs, and a run whose host died stayed Running for ever. Each test runs the real procedure of the databases repository with a lapsed row in the table and asserts that the row comes back,
/// and that the two sets of the procedure have different columns, because a caller tells the sets apart by their columns (the contract on ExecuteProcedureCommand).
/// </summary>
[Collection(nameof(RealMsSqlScratchCollection))]
public sealed class RealMsSqlProcedureResultSetsTests(RealMsSqlClaimProceduresFixture fixture) : IClassFixture<RealMsSqlClaimProceduresFixture>
{
    private const string Host = "FdwReference.Etl.Server";

    private static readonly Guid Tenant = Guid.Parse("22222222-0000-0000-0000-000000000002");
    private static readonly Guid Pipeline = Guid.Parse("44444444-0000-0000-0000-000000000004");

    private async Task Reset()
    {
        fixture.RequireDatabase();
        await fixture.Exec("DELETE FROM etl.PipelineRunClaim");
    }

    private Task InsertClaim(Guid run, string key, string leaseUntil) => fixture.Exec(
        "INSERT INTO etl.PipelineRunClaim (Id, TenantId, ExecutionId, PipelineId, KeyType, ClaimKey, Cap, State, ExecutingHost, ExecutingSlot, LeaseUntil) "
        + $"VALUES (NEWID(), '{Tenant}', '{run}', '{Pipeline}', 'WriteKey', '{key}', NULL, 'Claimed', '{Host}', NULL, {leaseUntil})");

    private Task<List<Dictionary<string, object?>>> Claim(Guid run, string key) => fixture.Call(
        "ClaimPipelineRun",
        ("TenantId", Tenant), ("ExecutionId", run), ("PipelineId", Pipeline), ("Keys", $"[{{\"keyType\":\"WriteKey\",\"claimKey\":\"{key}\",\"cap\":null}}]"),
        ("ExecutingHost", Host), ("ExecutingSlot", null), ("LeaseSeconds", 60), ("LockTimeoutMilliseconds", 30000));

    private static bool Has(Dictionary<string, object?> row, string column) => row.Keys.Any(key => string.Equals(key, column, StringComparison.OrdinalIgnoreCase));

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ASweepThatRenewsNoRunAnswersTheLapsedRowItDeletedAndNothingElse()
    {
        await Reset();
        var lapsed = Guid.NewGuid();
        await InsertClaim(lapsed, "k-lapsed", "DATEADD(MINUTE, -5, SYSDATETIMEOFFSET())");

        var rows = await fixture.Call(
            "RenewPipelineRunClaims", ("ExecutionIds", "[]"), ("ExecutingHost", Host), ("ExecutingSlot", null), ("LeaseSeconds", 60), ("LockTimeoutMilliseconds", 30000));

        var row = rows.ShouldHaveSingleItem();
        row["ExecutionId"].ShouldBe(lapsed);
        row["TenantId"].ShouldBe(Tenant);
        row["PipelineId"].ShouldBe(Pipeline);
        (await RowCount($"SELECT COUNT(*) FROM etl.PipelineRunClaim WHERE ExecutionId = '{lapsed}'")).ShouldBe(0, "the procedure deleted the lapsed row it answered");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ARenewalAnswersTheRenewedRunsAndTheLapsedRowsAsTwoSetsWithDifferentColumns()
    {
        await Reset();
        var live = Guid.NewGuid();
        var lapsed = Guid.NewGuid();
        await InsertClaim(live, "k-live", "DATEADD(MINUTE, 5, SYSDATETIMEOFFSET())");
        await InsertClaim(lapsed, "k-lapsed", "DATEADD(MINUTE, -5, SYSDATETIMEOFFSET())");

        var rows = await fixture.Call(
            "RenewPipelineRunClaims", ("ExecutionIds", $"[\"{live}\"]"), ("ExecutingHost", Host), ("ExecutingSlot", null), ("LeaseSeconds", 60), ("LockTimeoutMilliseconds", 30000));

        rows.Count.ShouldBe(2);
        var renewal = rows.Single(row => Has(row, "Renewed"));
        var lapsedRow = rows.Single(row => Has(row, "TenantId"));
        renewal["ExecutionId"].ShouldBe(live);
        lapsedRow["ExecutionId"].ShouldBe(lapsed);
        Has(renewal, "TenantId").ShouldBeFalse("a renewal has no TenantId");
        Has(lapsedRow, "Renewed").ShouldBeFalse("a lapsed row has no Renewed");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AClaimAnswersTheStateOfTheRunAndTheLapsedRowsAsTwoSetsWithDifferentColumns()
    {
        await Reset();
        var lapsed = Guid.NewGuid();
        var claiming = Guid.NewGuid();
        await InsertClaim(lapsed, "k-lapsed", "DATEADD(MINUTE, -5, SYSDATETIMEOFFSET())");

        var rows = await Claim(claiming, "k-claiming");

        rows.Count.ShouldBe(2);
        var state = rows.Single(row => Has(row, "Ahead"));
        var lapsedRow = rows.Single(row => Has(row, "TenantId"));
        state["ExecutionId"].ShouldBe(claiming);
        state["State"].ShouldBe("Claimed");
        lapsedRow["ExecutionId"].ShouldBe(lapsed);
        Has(state, "TenantId").ShouldBeFalse("a claim state has no TenantId");
        Has(lapsedRow, "Ahead").ShouldBeFalse("a lapsed row has no Ahead");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AReleaseAnswersThePromotedRunsAndTheLapsedRowsAsTwoSetsWithDifferentColumns()
    {
        await Reset();
        var holder = Guid.NewGuid();
        var waiting = Guid.NewGuid();
        var lapsed = Guid.NewGuid();
        (await Claim(holder, "k-shared")).Single(row => Has(row, "Ahead"))["State"].ShouldBe("Claimed");
        (await Claim(waiting, "k-shared")).Single(row => Has(row, "Ahead"))["State"].ShouldBe("Waiting");
        await InsertClaim(lapsed, "k-lapsed", "DATEADD(MINUTE, -5, SYSDATETIMEOFFSET())");

        var rows = await fixture.Call("ReleasePipelineRunClaims", ("ExecutionId", holder), ("LockTimeoutMilliseconds", 30000));

        rows.Count.ShouldBe(2);
        var promoted = rows.Single(row => !Has(row, "TenantId"));
        var lapsedRow = rows.Single(row => Has(row, "TenantId"));
        promoted["ExecutionId"].ShouldBe(waiting);
        lapsedRow["ExecutionId"].ShouldBe(lapsed);
        Has(promoted, "State").ShouldBeFalse("a promotion has no State");
        Has(promoted, "PipelineId").ShouldBeFalse("a promotion has no PipelineId");
    }

    private async Task<int> RowCount(string sql)
    {
        await using var connection = new SqlConnection(new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(RealMsSqlClaimProceduresFixture.ConnectionVariable))
        {
            InitialCatalog = fixture.Database,
            Pooling = false,
        }.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(sql, connection);
        return (int)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
