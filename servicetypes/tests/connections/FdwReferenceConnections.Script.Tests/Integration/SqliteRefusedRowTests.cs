using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fdw.Commands.Data;
using Fdw.Data.Abstractions;
using Fdw.Data.Sqlite;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Sql;
using Fdw.Services.Connections.Sqlite;
using FdwReferenceConnections.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using AdoCommand = Microsoft.Data.Sqlite.SqliteCommand;
using AdoConnection = Microsoft.Data.Sqlite.SqliteConnection;

namespace FdwReferenceConnections.Script.Tests.Integration;

/// <summary>The answer for a row (FDW-10657) or a statement (FDW-10661) a real SQLite file refuses. Each test has a file of its own.</summary>
[Collection(nameof(ScriptTestCollection))]
public sealed class SqliteRefusedRowTests : IAsyncLifetime
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"fdw-10657-{Guid.NewGuid():N}.db");

    public static TheoryData<string, int, int, int?, string, string> RefusedRows
    {
        get
        {
            var rows = new TheoryData<string, int, int, int?, string, string>();
            foreach (var route in (string[])["Insert", "Script", "UnitOfWork"])
            {
                rows.Add(route, 1, 1, 1, "SQLITE-40001", "line.id");
                rows.Add(route, 9, 99, 1, "SQLITE-40002", "foreign key");
                rows.Add(route, 9, 1, null, "SQLITE-90000", "line.amount");
                rows.Add(route, 9, 1, -1, "SQLITE-90001", "ck_line_amount");
            }

            return rows;
        }
    }

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await using var connection = new AdoConnection(Text);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new AdoCommand(
            """
            CREATE TABLE orders (id INTEGER PRIMARY KEY);
            CREATE TABLE line (
                id INTEGER PRIMARY KEY,
                order_id INTEGER NOT NULL REFERENCES orders (id),
                amount INTEGER NOT NULL CONSTRAINT ck_line_amount CHECK (amount > 0));
            CREATE TABLE late (id INTEGER PRIMARY KEY, order_id INTEGER NOT NULL REFERENCES orders (id) DEFERRABLE INITIALLY DEFERRED);
            CREATE TABLE codes (id INTEGER PRIMARY KEY, code INTEGER UNIQUE);
            CREATE TRIGGER codes_kept BEFORE DELETE ON codes BEGIN SELECT RAISE(ABORT, 'codes are kept'); END;
            INSERT INTO orders VALUES (1);
            INSERT INTO line VALUES (1, 1, 1);
            INSERT INTO codes VALUES (1, 7);
            """,
            connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        if (File.Exists(_file)) File.Delete(_file);
        return ValueTask.CompletedTask;
    }

    [Theory]
    [MemberData(nameof(RefusedRows))]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ARefusedRowHasItsOwnCodeOnEveryRoute(string route, int id, int order, int? amount, string code, string text)
    {
        var result = await Write(route, "line", Row(("id", id), ("order_id", order), ("amount", amount)));

        result.IsFailure.ShouldBeTrue();
        result.Messages[0].Code.ShouldBe(code);
        result.Messages[0].Message.ShouldContain(text);
        (await Count("line")).ShouldBe(1);
    }

    [Theory]
    [InlineData("Insert")]
    [InlineData("Script")]
    [InlineData("UnitOfWork")]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ARowTheDatabaseAcceptsIsWrittenOnEveryRoute(string route)
    {
        var result = await Write(route, "line", Row(("id", 9), ("order_id", 1), ("amount", 5)));

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        (await Count("line")).ShouldBe(2);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AValueAUniqueConstraintHasAlreadyIsAConflict()
    {
        var result = await Write("Insert", "codes", Row(("id", 9), ("code", 7)));

        result.IsFailure.ShouldBeTrue();
        result.Messages[0].Code.ShouldBe("SQLITE-40001");
        result.Messages[0].Message.ShouldContain("codes.code");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ADeferredForeignKeyIsAConflictAtTheCommit()
    {
        var row = Row(("id", 9), ("order_id", 99));

        await using (var unit = await Begin())
        {
            var written = await unit.Execute<int>(Insert(row), Container("late", row.Keys), TestContext.Current.CancellationToken);
            var committed = await unit.Commit(TestContext.Current.CancellationToken);

            written.IsSuccess.ShouldBeTrue(written.CurrentMessage);
            committed.IsFailure.ShouldBeTrue();
            committed.Messages[0].Code.ShouldBe("SQLITE-40002");
        }

        (await Count("late")).ShouldBe(0);
    }

    [Theory]
    [InlineData("DELETE FROM missing", "missing")]
    [InlineData("DELETE FRO line", "syntax error")]
    [InlineData("DELETE FROM codes", "codes are kept")]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AStatementWithAFaultIsRefused(string script, string text)
    {
        var result = await Run(script);

        result.IsFailure.ShouldBeTrue();
        result.Messages[0].Code.ShouldBe("SQLITE-22007");
        result.Messages[0].Message.ShouldContain(text);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AWriteToALockedDatabaseSucceedsWhenItIsTriedAgainAfterTheLock()
    {
        var row = Row(("id", 9), ("order_id", 1), ("amount", 5));
        IGenericResult locked;
        await using (var other = new AdoConnection(Text))
        {
            await other.OpenAsync(TestContext.Current.CancellationToken);
            await using var begin = new AdoCommand("BEGIN IMMEDIATE", other);
            await begin.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            locked = await Write("Insert", "line", row);
        }

        var again = await Write("Insert", "line", row);

        locked.IsFailure.ShouldBeTrue();
        locked.Messages[0].Code.ShouldBe("SQLITE-81001");
        again.IsSuccess.ShouldBeTrue(again.CurrentMessage);
        (await Count("line")).ShouldBe(2);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public async Task AWriteOnAReadOnlyConnectionIsRefused()
    {
        var row = Row(("id", 9), ("order_id", 1), ("amount", 5));

        var result = await Connection($"{Text};Mode=ReadOnly").Execute<int>(Insert(row), Container("line", row.Keys), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Messages[0].Code.ShouldBe("SQLITE-69001");
    }

    // Pooling off: a pooled connection keeps the file open after the test. The timeout is how long a write waits for a lock.
    private string Text => $"Data Source={_file};Foreign Keys=True;Pooling=False;Default Timeout=1";

    private async Task<IGenericResult> Write(string route, string table, Dictionary<string, object?> row)
    {
        switch (route)
        {
            case "Insert":
                return await Connection().Execute<int>(Insert(row), Container(table, row.Keys), TestContext.Current.CancellationToken);

            case "Script":
                return await Run($"INSERT INTO {table} ({string.Join(", ", row.Keys)}) VALUES ({string.Join(", ", row.Values.Select(value => value is null ? "NULL" : FormattableString.Invariant($"{value}")))})");

            default:
                await using (var unit = await Begin())
                {
                    var written = await unit.Execute<int>(Insert(row), Container(table, row.Keys), TestContext.Current.CancellationToken);
                    return written.IsSuccess ? await unit.Commit(TestContext.Current.CancellationToken) : written;
                }
        }
    }

    private static Dictionary<string, object?> Row(params (string Column, int? Value)[] values)
        => values.ToDictionary(value => value.Column, value => (object?)value.Value, StringComparer.Ordinal);

    private static InsertCommand<IDictionary<string, object?>> Insert(Dictionary<string, object?> row) => new([row]);

    private Task<IGenericResult<int>> Run(string script)
        => new SqliteScriptConnection(Connection()).Execute(new ScriptRunCommand(script, []), TestContext.Current.CancellationToken);

    private async Task<IDataConnectionTransaction> Begin()
    {
        var begun = await Connection().BeginTransaction(TestContext.Current.CancellationToken);
        begun.IsSuccess.ShouldBeTrue(begun.CurrentMessage);
        return begun.Value.ShouldNotBeNull();
    }

    private SqliteConnection Connection() => Connection(Text);

    private SqliteConnection Connection(string connectionString) =>
        new(
            NullLogger<SqliteConnection>.Instance,
            new SqliteConnectionConfiguration { Name = "Fdw10657", Cache = "Default", AuthenticationType = "None", DataSource = _file, Mode = "ReadWriteCreate", DefaultTimeout = 30, ForeignKeys = true },
            connectionString)
        {
            TranslationSettings = new TranslationSettings(50),
        };

    private static IDataContainer Container(string table, IEnumerable<string> columns)
    {
        var type = new Mock<IFieldType>();
        type.Setup(t => t.ClrType).Returns(typeof(int));
        type.Setup(t => t.TypeName).Returns("Int32");
        var fields = columns.Select(column =>
        {
            var field = new Mock<IField>();
            field.Setup(f => f.Name).Returns(column);
            field.Setup(f => f.IsNullable).Returns(true);
            field.Setup(f => f.FieldType).Returns(type.Object);
            return field.Object;
        }).ToArray();

        var schema = new Mock<IContainerSchema>();
        schema.Setup(s => s.Fields).Returns(fields);
        schema.Setup(s => s.GetReturnedFields(It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>())).Returns(fields);
        var containerType = new Mock<IContainerType>();
        containerType.Setup(t => t.Name).Returns("Table");
        var container = new Mock<IDataContainer>();
        container.Setup(c => c.Name).Returns(table);
        container.Setup(c => c.Path).Returns(new SqliteDatabasePath(table));
        container.Setup(c => c.Schema).Returns(schema.Object);
        container.Setup(c => c.ContainerType).Returns(containerType.Object);
        container.Setup(c => c.SupportedOperations).Returns(["Insert"]);
        return container.Object;
    }

    private async Task<long> Count(string table)
    {
        await using var connection = new AdoConnection(Text);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new AdoCommand($"SELECT count(*) FROM {table}", connection);
        return (await command.ExecuteScalarAsync(TestContext.Current.CancellationToken)).ShouldBeOfType<long>();
    }
}
