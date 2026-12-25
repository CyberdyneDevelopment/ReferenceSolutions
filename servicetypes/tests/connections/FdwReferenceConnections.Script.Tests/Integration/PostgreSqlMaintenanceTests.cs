using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Services.Connections.PostgreSql;
using Fdw.Services.Connections.Sql;
using FdwReferenceConnections.PostgreSql;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace FdwReferenceConnections.Script.Tests.Integration;

/// <summary>
/// The maintenance commands on a real PostgreSQL server (FDW-10372). Skipped unless FDW_TEST_POSTGRESQL_CONNECTION holds the connection string of
/// a login that may create a schema and an extension; each test makes its own schema and drops it.
/// </summary>
[Collection(nameof(ScriptTestCollection))]
public sealed class PostgreSqlMaintenanceTests : IAsyncDisposable
{
    private const string Variable = "FDW_TEST_POSTGRESQL_CONNECTION";

    private static readonly DateTimeOffset Cutoff = new(2026, 7, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly string? _server = Environment.GetEnvironmentVariable(Variable);
    private readonly string _schema = $"p10372_{Guid.NewGuid():N}"[..16];
    private bool _started;

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_started)
            await Exec($"DROP SCHEMA IF EXISTS {_schema} CASCADE");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AFragmentedIndexIsRebuiltAndOneBetweenThePercentsIsLeftAsItIs()
    {
        await Start();
        await Exec($"CREATE TABLE {_schema}.shuffled (id text NOT NULL)");
        await Exec($"CREATE INDEX \"Odd Name\" ON {_schema}.shuffled (id)");
        await Exec($"INSERT INTO {_schema}.shuffled SELECT md5(n::text) FROM generate_series(1, 20000) AS n");
        MaintainedObject[] tables = [new(_schema, "shuffled")];

        var left = await Run(new RebuildIndexesCommand(false, tables, 5, 100, 1, null));
        var rebuilt = await Run(new RebuildIndexesCommand(false, tables, 5, 5, 1, null));
        var again = await Run(new RebuildIndexesCommand(false, tables, 5, 5, 1, null));

        left.Actions.ShouldHaveSingleItem().ShouldBe(new MaintenanceAction($"{_schema}.shuffled.Odd Name", "LeftAsIs"));
        rebuilt.Actions.ShouldHaveSingleItem().ShouldBe(new MaintenanceAction($"{_schema}.shuffled.Odd Name", "Rebuild"));
        again.Actions.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ATableIsAnalyzedAndAMissingTableRunsNothing()
    {
        await Start();
        await Exec($"CREATE TABLE {_schema}.\"Orders\" (id int NOT NULL)");
        await Exec($"INSERT INTO {_schema}.\"Orders\" SELECT generate_series(1, 500)");
        var orders = new MaintainedObject(_schema, "Orders");
        var analyzed = $"SELECT count(*) FROM pg_stats WHERE schemaname = '{_schema}' AND tablename = 'Orders'";

        var missing = await Connection().Execute(
            new UpdateStatisticsCommand(false, [orders, new MaintainedObject(_schema, "orders")], null), TestContext.Current.CancellationToken);
        var before = await Count(analyzed);
        var updated = await Run(new UpdateStatisticsCommand(false, [orders], null));

        missing.IsFailure.ShouldBeTrue();
        missing.CurrentMessage.ShouldNotBeNull().ShouldContain($"{_schema}.orders does not exist");
        before.ShouldBe(0);
        updated.Actions.ShouldHaveSingleItem().ShouldBe(new MaintenanceAction($"{_schema}.Orders", "UpdateStatistics"));
        (await Count(analyzed)).ShouldBe(1);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData(" PARTITION BY RANGE (id)", "CREATE TABLE {0}.log_low PARTITION OF {0}.log FOR VALUES FROM (0) TO (3); CREATE TABLE {0}.log_high PARTITION OF {0}.log FOR VALUES FROM (3) TO (100)")]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task APurgeDeletesOnlyOlderRowsAndAtMostTheStatedNumber(string partitioned, string partitions)
    {
        await Start();
        await Exec($"CREATE TABLE {_schema}.log (id int NOT NULL, at timestamptz NULL, local_at timestamp NOT NULL){partitioned}");
        if (partitions.Length > 0)
            await Exec(partitions.Replace("{0}", _schema, StringComparison.Ordinal));

        await Exec($"""
            INSERT INTO {_schema}.log VALUES
                (1, '2026-06-01T00:00:00+00', '2026-06-01T00:00:00'),
                (2, '2026-07-01T12:00:00+00', '2026-07-01T07:00:00'),
                (3, '2026-06-02T00:00:00+00', '2026-06-02T00:00:00'),
                (4, '2026-07-01T13:30:00+02', '2026-07-01T06:59:00'),
                (5, NULL, '2026-07-01T08:00:00')
            """);
        var log = new MaintainedObject(_schema, "log");
        PurgeRowsCommand Purge(int mostRows) => new(log, "at", Cutoff, null, mostRows, null);

        (await Run(Purge(2))).Rows.ShouldBe(2);
        (await Run(Purge(2))).Rows.ShouldBe(1);
        (await Run(Purge(2))).Rows.ShouldBe(0);
        (await Count($"SELECT count(*) FROM {_schema}.log WHERE id IN (2, 5)")).ShouldBe(2);
        (await Count($"SELECT count(*) FROM {_schema}.log")).ShouldBe(2);

        // 12:00 UTC is 07:00 in Chicago in July: the row of 07:00 stays until the moment is later.
        (await Run(new PurgeRowsCommand(log, "local_at", Cutoff, "America/Chicago", 10, null))).Rows.ShouldBe(0);
        (await Run(new PurgeRowsCommand(log, "local_at", Cutoff.AddMinutes(1), "America/Chicago", 10, null))).Rows.ShouldBe(1);
    }

    [Theory]
    [InlineData("local_at", null, "requires the time zone")]
    [InlineData("at", "America/Chicago", "takes no time zone")]
    [InlineData("note", null, "has no dates")]
    [InlineData("missing", null, "has no column")]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task APurgeByAColumnItCannotCompareDeletesNothing(string column, string? zone, string reason)
    {
        await Start();
        await Exec($"CREATE TABLE {_schema}.log (at timestamptz NOT NULL, local_at timestamp NOT NULL, note text NULL)");
        await Exec($"INSERT INTO {_schema}.log VALUES ('2020-01-01T00:00:00+00', '2020-01-01', '2020-01-01')");

        var result = await Connection().Execute(
            new PurgeRowsCommand(new MaintainedObject(_schema, "log"), column, Cutoff, zone, 10, null), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.CurrentMessage.ShouldNotBeNull().ShouldContain(reason);
        (await Count($"SELECT count(*) FROM {_schema}.log")).ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ALogBackupAndAnErrorLogCycleAreNotSupported()
    {
        await Start();
        var backup = await Connection().Execute(new BackUpLogCommand("/tmp/log", null), TestContext.Current.CancellationToken);
        var cycle = await Connection().Execute(new CycleErrorLogCommand(null, null), TestContext.Current.CancellationToken);

        backup.Messages.ShouldHaveSingleItem().Code.ShouldBe("MAINTENANCE-21001");
        cycle.Messages.ShouldHaveSingleItem().Code.ShouldBe("MAINTENANCE-21001");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ACommandStopsAtItsOwnTimeoutAndTheFailureSaysWhoSetIt()
    {
        await Start();
        await Exec($"CREATE TABLE {_schema}.log (at timestamptz NOT NULL)");
        await Exec($"INSERT INTO {_schema}.log VALUES ('2020-01-01T00:00:00+00')");
        await using var holder = new NpgsqlConnection(_server);
        await holder.OpenAsync(TestContext.Current.CancellationToken);
        await using var held = await holder.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await using var hold = new NpgsqlCommand($"UPDATE {_schema}.log SET at = at", holder, held);
        await hold.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);

        var result = await Connection().Execute(
            new PurgeRowsCommand(new MaintainedObject(_schema, "log"), "at", Cutoff, null, 10, new MaintenanceTimeout(TimeSpan.FromSeconds(1), "step 'Nightly'")),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Messages[0].Code.ShouldBe("PGSQL-81011");
        result.Messages[0].Message.ShouldContain("step 'Nightly'");
    }

    // Called first by every test, so a round without the server shows each one skipped.
    private async Task Start()
    {
        Assert.SkipUnless(!string.IsNullOrWhiteSpace(_server), $"{Variable} holds no PostgreSQL server: the maintenance tests need one.");
        await Exec("CREATE EXTENSION IF NOT EXISTS pgstattuple");
        await Exec($"CREATE SCHEMA {_schema}");
        _started = true;
    }

    private async Task<MaintenanceOutcome> Run(IMaintenanceCommand command)
    {
        var result = await Connection().Execute(command, TestContext.Current.CancellationToken);
        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        return result.Value.ShouldNotBeNull();
    }

    private PostgreSqlScriptConnection Connection() =>
        new(new PostgreSqlConnection(NullLogger<PostgreSqlConnection>.Instance, new PostgreSqlConnectionConfiguration(), new NpgsqlConnection(_server), "Fdw10372", 30)
        {
            TranslationSettings = new TranslationSettings(50),
        });

    private async Task Exec(string sql)
    {
        await using var connection = new NpgsqlConnection(_server);
        await connection.OpenAsync(CancellationToken.None);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }

    private async Task<long> Count(string sql)
    {
        await using var connection = new NpgsqlConnection(_server);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        return (await command.ExecuteScalarAsync(TestContext.Current.CancellationToken)).ShouldBeOfType<long>();
    }
}
