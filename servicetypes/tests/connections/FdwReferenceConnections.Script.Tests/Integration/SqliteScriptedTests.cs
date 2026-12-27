using Fdw.Data.Sqlite;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Sqlite;
using FdwReferenceConnections.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Script.Tests.Integration;

/// <summary>
/// Scripts run against a real SQLite file (FDW-1441): a command changes rows and answers how many, a query answers its rows
/// by column name, and every value travels as a parameter.
/// </summary>
[Collection(nameof(ScriptTestCollection))]
public sealed class SqliteScriptedTests : IAsyncLifetime
{
    private static readonly string DbPath = Path.Combine(Path.GetTempPath(), "fdw-sqlite-scripted-tests.db");

    private IScriptedDataConnection? _connection;

    public async ValueTask InitializeAsync()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(DbPath)) File.Delete(DbPath);

        using (var adoConn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={DbPath}"))
        {
            await adoConn.OpenAsync().ConfigureAwait(false);
            using var cmd = adoConn.CreateCommand();
            cmd.CommandText = "CREATE TABLE teams (id INTEGER PRIMARY KEY, name TEXT NOT NULL, founded INTEGER NULL)";
            await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        var factory = new SqliteConnectionFactory(NullLogger<SqliteConnectionFactory>.Instance, NullLogger<FdwReferenceConnections.Sqlite.SqliteConnection>.Instance) { DefaultMaxParametersBeforeTempTable = 50 };
        var created = factory.Create(new SqliteConnectionConfiguration { Cache = "Default", AuthenticationType = "None", DataSource = DbPath, Mode = "ReadWriteCreate", DefaultTimeout = 30 }, resolvedSecret: null);
        created.IsSuccess.ShouldBeTrue(created.CurrentMessage);
        _connection = new SqliteScriptConnection(created.Value.ShouldBeOfType<FdwReferenceConnections.Sqlite.SqliteConnection>());
    }

    public ValueTask DisposeAsync()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(DbPath)) File.Delete(DbPath);
        return ValueTask.CompletedTask;
    }

    private async Task<int> Insert(int id, string name, int? founded)
    {
        var result = await _connection!.Execute(
            new ScriptRunCommand(
                "INSERT INTO teams (id, name, founded) VALUES (@Id, @Name, @Founded)",
                [new ScriptParameter("Id", id), new ScriptParameter("Name", name), new ScriptParameter("Founded", founded)]),
            TestContext.Current.CancellationToken);
        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        return result.Value;
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataGateway")]
    public async Task ARunScriptAnswersTheRowsItAffected()
    {
        (await Insert(1, "Bills", 1960)).ShouldBe(1);
        (await Insert(2, "Jets", 1960)).ShouldBe(1);

        var result = await _connection!.Execute(
            new ScriptRunCommand("UPDATE teams SET founded = @Year WHERE founded = @Old", [new ScriptParameter("Year", 1961), new ScriptParameter("Old", 1960)]),
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        result.Value.ShouldBe(2);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataGateway")]
    public async Task AReadScriptAnswersItsRowsByColumnNameAndADatabaseNullIsNull()
    {
        await Insert(1, "Bills", 1960);
        await Insert(2, "Giants", null);

        var result = await _connection!.Execute(
            new ScriptReadCommand("SELECT id, name AS Team, founded FROM teams WHERE id >= @From ORDER BY id", [new ScriptParameter("From", 1)], null),
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        var rows = result.Value.ShouldNotBeNull();
        rows.Select(row => row["Team"]).ShouldBe(["Bills", "Giants"]);
        rows[0]["founded"].ShouldBe(1960L);
        rows[1]["founded"].ShouldBeNull();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AValueThatLooksLikeSqlIsStoredAsTextAndRunsNothing()
    {
        const string hostile = "x'); DROP TABLE teams; --";
        await Insert(1, hostile, 1960);

        var result = await _connection!.Execute(
            new ScriptReadCommand("SELECT name FROM teams", [], null), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        result.Value.ShouldNotBeNull().Single()["name"].ShouldBe(hostile);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AReadThatSelectsMoreThanItsTakeFails()
    {
        await Insert(1, "Bills", 1960);
        await Insert(2, "Jets", 1960);

        var result = await _connection!.Execute(
            new ScriptReadCommand("SELECT name FROM teams", [], 1), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AScriptTheDatabaseRefusesFailsWithItsReason()
    {
        var result = await _connection!.Execute(
            new ScriptReadCommand("SELECT * FROM no_such_table", [], null), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.CurrentMessage.ShouldNotBeNull();
    }

    // FDW-10829: ATTACH and VACUUM INTO are refused on every route, and the pooled connection attaches again after a script.
    [Theory]
    [InlineData("ATTACH DATABASE ':memory:' AS outside")]
    [InlineData("VACUUM INTO '{0}'")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AScriptReachesNoOtherFile(string text)
    {
        var token = TestContext.Current.CancellationToken;
        var file = Path.Combine(Path.GetTempPath(), $"fdw-10829-{Guid.NewGuid():N}.db");
        var script = text.Replace("{0}", file, StringComparison.Ordinal);

        var ran = await _connection!.Execute(new ScriptRunCommand(script, []), token);
        var read = await _connection.Execute(new ScriptReadCommand(script, [], null), token);
        var streamed = await _connection.Execute(new ScriptStreamCommand(script, [], null), token);

        ran.IsFailure.ShouldBeTrue();
        read.IsFailure.ShouldBeTrue();
        streamed.IsFailure.ShouldBeTrue();
        File.Exists(file).ShouldBeFalse();
        (await Insert(1, "Bills", 1960)).ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task TheLimitOfAScriptEndsWithIt()
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var attach = connection.CreateCommand();
        attach.CommandText = "ATTACH DATABASE ':memory:' AS outside";

        using (new SqliteAttachLimit(connection))
        {
            await Should.ThrowAsync<Microsoft.Data.Sqlite.SqliteException>(() => attach.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        }

        await attach.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    // FDW-4903: a streamed read answers a record source that reads each row when it is asked for.
    private async Task<Fdw.Data.RowSources.Abstractions.IRecordSource<Fdw.Data.RowSources.Abstractions.DataRecord>> OpenStream(string text, int? take)
    {
        var opened = await _connection!.Execute(new ScriptStreamCommand(text, [], take), TestContext.Current.CancellationToken);
        opened.IsSuccess.ShouldBeTrue(opened.CurrentMessage);
        return opened.Value.ShouldNotBeNull();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataGateway")]
    public async Task AStreamedScriptAnswersItsRowsByColumnNameAndADatabaseNullIsNull()
    {
        await Insert(1, "Bills", 1960);
        await Insert(2, "Giants", null);

        var source = await OpenStream("SELECT id, name AS Team, founded FROM teams ORDER BY id", null);
        var teams = new System.Collections.Generic.List<object?>();
        var founded = new System.Collections.Generic.List<object?>();
        await using (source)
        {
            await foreach (var record in source.Read(TestContext.Current.CancellationToken))
            {
                record.IsSuccess.ShouldBeTrue(record.CurrentMessage);
                teams.Add(record.Value["Team"]);
                founded.Add(record.Value["founded"]);
            }
        }

        source.Schema.Fields.Select(field => field.Name).ShouldBe(["id", "Team", "founded"]);
        teams.ShouldBe(["Bills", "Giants"]);
        founded.ShouldBe([1960L, null]);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AStreamedScriptThatSelectsMoreThanItsTakeEndsWithAFailedRecordAfterTheRowsItMayRead()
    {
        await Insert(1, "Bills", 1960);
        await Insert(2, "Jets", 1960);
        await Insert(3, "Giants", 1925);

        var source = await OpenStream("SELECT name FROM teams ORDER BY id", 2);
        var outcomes = new System.Collections.Generic.List<bool>();
        string? failure = null;
        await using (source)
        {
            await foreach (var record in source.Read(TestContext.Current.CancellationToken))
            {
                outcomes.Add(record.IsSuccess);
                if (record.IsFailure)
                    failure = record.CurrentMessage;
            }
        }

        outcomes.ShouldBe([true, true, false]);
        failure.ShouldNotBeNull().ShouldContain("2 row");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AStreamTheCallerStopsEarlyReleasesItsConnectionSoTheTableCanBeWritten()
    {
        await Insert(1, "Bills", 1960);
        await Insert(2, "Jets", 1960);

        var source = await OpenStream("SELECT name FROM teams ORDER BY id", null);
        await foreach (var record in source.Read(TestContext.Current.CancellationToken))
        {
            record.IsSuccess.ShouldBeTrue(record.CurrentMessage);
            break;
        }

        // Why a write proves it: an open reader holds a shared lock, and a write cannot commit while one is held.
        (await Insert(3, "Giants", 1925)).ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ACancelledStreamReleasesItsConnectionSoTheTableCanBeWritten()
    {
        await Insert(1, "Bills", 1960);
        await Insert(2, "Jets", 1960);

        var source = await OpenStream("SELECT name FROM teams ORDER BY id", null);
        using var cancel = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await Should.ThrowAsync<System.OperationCanceledException>(async () =>
        {
            await foreach (var record in source.Read(cancel.Token))
            {
                record.IsSuccess.ShouldBeTrue(record.CurrentMessage);
                await cancel.CancelAsync();
            }
        });

        (await Insert(3, "Giants", 1925)).ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AStreamedScriptTheDatabaseRefusesFailsWithItsReason()
    {
        var result = await _connection!.Execute(
            new ScriptStreamCommand("SELECT * FROM no_such_table", [], null), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        result.CurrentMessage.ShouldNotBeNull();
    }
}
