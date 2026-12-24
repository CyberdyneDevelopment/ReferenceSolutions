using Fdw.Data.Sqlite;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Deletes;
using Fdw.Commands.Data.Updates;
using Fdw.Commands.Data.Upserts;
using Fdw.Data.Abstractions;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Sql;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Sqlite.Tests.Integration;

/// <summary>
/// SQLite writes a whole batch set-based (FDW-4953, FDW-4954, FDW-4955): a bulk update, bulk delete and upsert are each one statement for a
/// batch within the parameter limit, a batch past it lands whole, and the rows end up as a row-by-row write would have left them. Runs against
/// a real SQLite file database.
/// </summary>
[Collection(nameof(SqliteTestCollection))]
public sealed class SqliteSetBasedWriteTests : IAsyncLifetime
{
    private static readonly string DbPath = Path.Combine(Path.GetTempPath(), "fdw-sqlite-set-based-write-tests.db");

    // The setting a connection of this kind declares, so the statement counts below are the ones a connection sends.
    private static readonly TranslationSettings Settings = new(50);

    private readonly SqliteConnectionFactory _factory = new(NullLogger<SqliteConnectionFactory>.Instance, NullLogger<SqliteConnection>.Instance)
    {
        DefaultMaxParametersBeforeTempTable = 50,
    };

    private readonly SqliteConnectionConfiguration _config = new()
    {
        Cache = "Default",
        AuthenticationType = "None",
        DataSource = DbPath,
        Mode = "ReadWriteCreate",
        DefaultTimeout = 30,
    };

    private readonly IDataContainer _items = Container("items", ("code", false), ("name", false), ("status", false));

    private readonly IDataContainer _history = Container("history", ("id", true), ("code", false), ("name", false), ("valid_from", false), ("valid_to", false), ("is_current", false));

    private IDataConnection? _connection;

    public async ValueTask InitializeAsync()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(DbPath)) File.Delete(DbPath);

        // DDL only, by direct ADO: creating the tables is not an FDW data operation.
        using var adoConn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={DbPath}");
        await adoConn.OpenAsync().ConfigureAwait(false);
        using var cmd = adoConn.CreateCommand();
        cmd.CommandText =
            "CREATE TABLE items (code TEXT PRIMARY KEY, name TEXT NOT NULL, status TEXT NOT NULL);"
            + "CREATE TABLE history (id INTEGER PRIMARY KEY AUTOINCREMENT, code TEXT NOT NULL, name TEXT NOT NULL, valid_from TEXT, valid_to TEXT, is_current INTEGER);";
        await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);

        var created = _factory.Create(_config, resolvedSecret: null);
        created.IsSuccess.ShouldBeTrue(created.CurrentMessage);
        _connection = (IDataConnection)created.Value!;
    }

    public ValueTask DisposeAsync()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(DbPath)) File.Delete(DbPath);
        return ValueTask.CompletedTask;
    }

    private static Dictionary<string, object?> Item(string code, string name, string status = "open")
        => new() { ["code"] = code, ["name"] = name, ["status"] = status };

    private static int Count(string sql, string word) => Regex.Matches(sql, $@"\b{word}\b", RegexOptions.None, TimeSpan.FromSeconds(1)).Count;

    private async Task Seed(params Dictionary<string, object?>[] rows)
    {
        var inserted = await _connection!.Execute<int>(new InsertCommand<Dictionary<string, object?>>(rows), _items, TestContext.Current.CancellationToken);
        inserted.IsSuccess.ShouldBeTrue(inserted.CurrentMessage);
    }

    private async Task<Dictionary<string, Dictionary<string, object?>>> Items()
    {
        var read = await _connection!.Execute<IEnumerable<Dictionary<string, object?>>>(new QueryCommand<object>(), _items, TestContext.Current.CancellationToken);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        return read.Value!.ToDictionary(row => (string)row["code"]!, StringComparer.Ordinal);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ABulkUpdateIsOneStatementAndUpdatesOnlyTheMatchedRows()
    {
        // Arrange
        await Seed(Item("A", "a"), Item("B", "b"), Item("C", "c"));
        var command = new BulkUpdateCommand<Dictionary<string, object?>>([Item("A", "a2"), Item("C", "c2"), Item("Z", "z")], new BulkUpdateOptions(["code"], ["name"]));

        // Act
        var translated = await new SqliteBulkUpdateTranslator().Translate(command, _items, Settings, NullLogger.Instance, TestContext.Current.CancellationToken);
        var updated = await _connection!.Execute<int>(command, _items, TestContext.Current.CancellationToken);

        // Assert
        Count(translated.Value!.CommandText, "UPDATE").ShouldBe(1);
        updated.IsSuccess.ShouldBeTrue(updated.CurrentMessage);
        updated.Value.ShouldBe(2);
        var rows = await Items();
        rows["A"]["name"].ShouldBe("a2");
        rows["B"]["name"].ShouldBe("b");
        rows["C"]["name"].ShouldBe("c2");
        rows.ContainsKey("Z").ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ABulkUpdatePastTheParameterLimitIsSplitOnlyThereAndLandsWhole()
    {
        // Arrange: 60 rows of 2 values is 120 parameters, past the 50 one statement may bind.
        var seeded = Enumerable.Range(1, 60).Select(i => Item($"K{i:D3}", "old")).ToArray();
        await Seed(seeded);
        var command = new BulkUpdateCommand<Dictionary<string, object?>>(
            seeded.Select(row => Item((string)row["code"]!, "new")).ToList(), new BulkUpdateOptions(["code"], ["name"]));

        // Act
        var translated = await new SqliteBulkUpdateTranslator().Translate(command, _items, Settings, NullLogger.Instance, TestContext.Current.CancellationToken);
        var updated = await _connection!.Execute<int>(command, _items, TestContext.Current.CancellationToken);

        // Assert: 25 rows per statement, so 3 statements, inside one savepoint
        Count(translated.Value!.CommandText, "UPDATE").ShouldBe(3);
        translated.Value.CommandText.ShouldStartWith("SAVEPOINT ");
        updated.IsSuccess.ShouldBeTrue(updated.CurrentMessage);
        updated.Value.ShouldBe(60);
        (await Items()).Values.ShouldAllBe(row => (string)row["name"]! == "new");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ABulkDeleteIsOneStatementAndRemovesOnlyTheMatchedRows()
    {
        // Arrange
        await Seed(Item("A", "a"), Item("B", "b"), Item("C", "c"));
        var command = new BulkDeleteCommand<Dictionary<string, object?>>(
            [new Dictionary<string, object?> { ["code"] = "A" }, new Dictionary<string, object?> { ["code"] = "C" }, new Dictionary<string, object?> { ["code"] = "Z" }],
            new BulkDeleteOptions(["code"]));

        // Act
        var translated = await new SqliteBulkDeleteTranslator().Translate(command, _items, Settings, NullLogger.Instance, TestContext.Current.CancellationToken);
        var deleted = await _connection!.Execute<int>(command, _items, TestContext.Current.CancellationToken);

        // Assert
        Count(translated.Value!.CommandText, "DELETE").ShouldBe(1);
        deleted.IsSuccess.ShouldBeTrue(deleted.CurrentMessage);
        deleted.Value.ShouldBe(2);
        (await Items()).Keys.ShouldBe(["B"]);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AnUpsertUpdatesTheChangedRowsInsertsTheNewKeysAndLeavesTheRestUntouched()
    {
        // Arrange: A unchanged on its compare column, B changed, N new. Status is written but not compared.
        await Seed(Item("A", "a", "open"), Item("B", "b", "open"));
        var command = new BulkUpsertCommand<Dictionary<string, object?>>(
            [Item("A", "a", "closed"), Item("B", "b2", "closed"), Item("N", "n", "open")],
            new UpsertOptions(["code"], ["name"], ["code", "name", "status"]));

        // Act
        var translated = await new SqliteBulkUpsertTranslator().Translate(command, _items, Settings, NullLogger.Instance, TestContext.Current.CancellationToken);
        var written = await _connection!.Execute<int>(command, _items, TestContext.Current.CancellationToken);

        // Assert: one update and one insert, never a delete; the unchanged row is not counted
        Count(translated.Value!.CommandText, "UPDATE").ShouldBe(1);
        Count(translated.Value.CommandText, "INSERT").ShouldBe(1);
        Count(translated.Value.CommandText, "DELETE").ShouldBe(0);
        written.IsSuccess.ShouldBeTrue(written.CurrentMessage);
        written.Value.ShouldBe(2);
        var rows = await Items();
        rows["A"]["status"].ShouldBe("open");
        rows["B"]["name"].ShouldBe("b2");
        rows["B"]["status"].ShouldBe("closed");
        rows["N"]["name"].ShouldBe("n");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AVersionedUpsertClosesTheChangedVersionAndInsertsTheNewOne()
    {
        // Arrange
        var options = new UpsertOptions(["code"], ["name"], ["code", "name"])
        {
            Versioning = new VersioningOptions("valid_from", "valid_to") { CurrentFlagColumn = "is_current" },
        };
        var first = await _connection!.Execute<int>(
            new BulkUpsertCommand<Dictionary<string, object?>>([new() { ["code"] = "A", ["name"] = "a" }], options), _history, TestContext.Current.CancellationToken);
        first.IsSuccess.ShouldBeTrue(first.CurrentMessage);

        // Act
        var second = await _connection!.Execute<int>(
            new BulkUpsertCommand<Dictionary<string, object?>>([new() { ["code"] = "A", ["name"] = "a2" }], options), _history, TestContext.Current.CancellationToken);

        // Assert: the old version closed, the new one current
        second.IsSuccess.ShouldBeTrue(second.CurrentMessage);
        second.Value.ShouldBe(2);
        var read = await _connection!.Execute<IEnumerable<Dictionary<string, object?>>>(new QueryCommand<object>(), _history, TestContext.Current.CancellationToken);
        var versions = read.Value!.ToList();
        versions.Count.ShouldBe(2);
        var current = versions.Single(row => Convert.ToInt64(row["is_current"], System.Globalization.CultureInfo.InvariantCulture) == 1);
        current["name"].ShouldBe("a2");
        current["valid_to"].ShouldBeNull();
        var closed = versions.Single(row => Convert.ToInt64(row["is_current"], System.Globalization.CultureInfo.InvariantCulture) == 0);
        closed["name"].ShouldBe("a");
        closed["valid_to"].ShouldNotBeNull();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task EachWriteReportsOnlyTheRowsItTouchedOnAHandleThatWroteBefore()
    {
        // Arrange: the seed's insert of four rows is the last write on the pooled handle the next command runs on (FDW-5127).
        await Seed(Item("A", "a", "open"), Item("B", "b", "open"), Item("C", "c", "open"), Item("D", "d", "open"));
        var delete = new BulkDeleteCommand<Dictionary<string, object?>>(
            [new Dictionary<string, object?> { ["code"] = "A" }, new Dictionary<string, object?> { ["code"] = "Z" }], new BulkDeleteOptions(["code"]));
        var upsert = new BulkUpsertCommand<Dictionary<string, object?>>(
            [Item("B", "b2", "open"), Item("C", "c", "open"), Item("N", "n", "open")], new UpsertOptions(["code"], ["name"], ["code", "name", "status"]));

        // Act: each write follows another on the same handle
        var deleted = await _connection!.Execute<int>(delete, _items, TestContext.Current.CancellationToken);
        var written = await _connection.Execute<int>(upsert, _items, TestContext.Current.CancellationToken);

        // Assert: the delete removed A only, and the upsert changed B and inserted N; neither count carries an earlier write's rows
        deleted.IsSuccess.ShouldBeTrue(deleted.CurrentMessage);
        deleted.Value.ShouldBe(1);
        written.IsSuccess.ShouldBeTrue(written.CurrentMessage);
        written.Value.ShouldBe(2);
        (await Items()).Keys.Order(StringComparer.Ordinal).ToList().ShouldBe(["B", "C", "D", "N"]);
    }

    private static IDataContainer Container(string table, params (string Name, bool Identity)[] columns)
    {
        var fields = columns.Select(column =>
        {
            var field = new Mock<IField>();
            field.Setup(x => x.Name).Returns(column.Name);
            field.Setup(x => x.IsIdentity).Returns(column.Identity);
            field.Setup(x => x.IsComputed).Returns(false);
            field.Setup(x => x.IsSystemProvided).Returns(false);
            return field.Object;
        }).ToArray();

        var schema = new Mock<IContainerSchema>();
        schema.Setup(s => s.Fields).Returns(fields);
        schema.Setup(s => s.GetReturnedFields(It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>())).Returns(fields);

        var container = new Mock<IDataContainer>();
        container.Setup(c => c.Name).Returns(table);
        container.As<IStorageContainer>().Setup(c => c.Path).Returns(new SqliteDatabasePath(table));
        container.Setup(c => c.Schema).Returns(schema.Object);
        container.Setup(c => c.Metadata).Returns(new Dictionary<string, object>(StringComparer.Ordinal));
        container.Setup(c => c.Keys).Returns(TestPrimaryKeys.On(columns[0].Name));
        container.Setup(c => c.ReferencingKeys)
            .Returns(GenericResult<IReadOnlyList<ReferencingKeyBinding>>.Success([]));
        return container.Object;
    }
}
