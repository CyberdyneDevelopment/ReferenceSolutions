using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Commands.Data;
using Fdw.Data.Abstractions;
using Fdw.Data.PostgreSql;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.PostgreSql;
using Fdw.Services.Connections.Sql;
using FdwReferenceConnections.PostgreSql;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace FdwReferenceConnections.Script.Tests.Integration;

/// <summary>
/// The answer for a row (FDW-10612) or a statement (FDW-10661) a real PostgreSQL server refuses. Skipped unless FDW_TEST_POSTGRESQL_CONNECTION
/// holds the connection string of a login that may create a schema and a role; each test makes its own of both and drops them.
/// </summary>
[Collection(nameof(ScriptTestCollection))]
public sealed class PostgreSqlRefusedRowTests : IAsyncDisposable
{
    private const string Variable = "FDW_TEST_POSTGRESQL_CONNECTION";

    private readonly string? _server = Environment.GetEnvironmentVariable(Variable);
    private readonly string _schema = $"p10612_{Guid.NewGuid():N}"[..16];

    // Random, used once, and never written anywhere. Scripts run as this login, because one of a superuser is refused (FDW-10829).
    private readonly string _password = Guid.NewGuid().ToString("N");
    private bool _started;

    public static TheoryData<string, int, int, int?, string, string> RefusedRows
    {
        get
        {
            var rows = new TheoryData<string, int, int, int?, string, string>();
            foreach (var route in (string[])["Insert", "Copy", "Script", "UnitOfWork"])
            {
                rows.Add(route, 1, 1, 1, "PGSQL-40001", "unique");
                rows.Add(route, 9, 99, 1, "PGSQL-40002", "foreign key");
                rows.Add(route, 9, 1, null, "PGSQL-90000", "amount");
                rows.Add(route, 9, 1, -1, "PGSQL-90001", "ck_line_amount");
            }

            return rows;
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_started)
            await Exec($"DROP SCHEMA IF EXISTS {_schema} CASCADE; DROP ROLE IF EXISTS {_schema}");
    }

    [Theory]
    [MemberData(nameof(RefusedRows))]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ARefusedRowHasItsOwnCodeOnEveryRoute(string route, int id, int order, int? amount, string code, string text)
    {
        await Start();
        var row = new Dictionary<string, object?>(StringComparer.Ordinal) { ["id"] = id, ["order_id"] = order, ["amount"] = amount };

        var result = await Write(route, "line", row);

        result.IsFailure.ShouldBeTrue();
        result.Messages[0].Code.ShouldBe(code);
        result.Messages[0].Message.ShouldContain(text);
        (await Count("line")).ShouldBe(1);
    }

    [Theory]
    [InlineData("Insert")]
    [InlineData("Copy")]
    [InlineData("Script")]
    [InlineData("UnitOfWork")]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ARowTheServerAcceptsIsWrittenOnEveryRoute(string route)
    {
        await Start();
        var row = new Dictionary<string, object?>(StringComparer.Ordinal) { ["id"] = 9, ["order_id"] = 1, ["amount"] = 5 };

        var result = await Write(route, "line", row);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        (await Count("line")).ShouldBe(2);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ADeferredForeignKeyIsAConflictAtTheCommit()
    {
        await Start();
        var row = new Dictionary<string, object?>(StringComparer.Ordinal) { ["id"] = 9, ["order_id"] = 99 };

        await using var unit = await Begin();
        var written = await unit.Execute<int>(Insert(row), Container("late", row.Keys), TestContext.Current.CancellationToken);
        var committed = await unit.Commit(TestContext.Current.CancellationToken);

        written.IsSuccess.ShouldBeTrue(written.CurrentMessage);
        committed.IsFailure.ShouldBeTrue();
        committed.Messages[0].Code.ShouldBe("PGSQL-40002");
        (await Count("late")).ShouldBe(0);
    }

    [Theory]
    [InlineData("DELETE FROM {0}.missing", "PGSQL-30000", "missing")]
    [InlineData("DELETE FRO {0}.line", "PGSQL-22007", "42601")]
    [InlineData("UPDATE {0}.line SET amount = amount / 0", "PGSQL-22007", "22012")]
    [InlineData("DELETE FROM {0}.orders WHERE id = 2", "PGSQL-40002", "foreign key")]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AStatementTheServerRefusesHasItsOwnCode(string script, string code, string text)
    {
        await Start();

        var result = await Script(Connection(0, ScriptLogin())).Execute(
            new ScriptRunCommand(script.Replace("{0}", _schema, StringComparison.Ordinal), []), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Messages[0].Code.ShouldBe(code);
        result.Messages[0].Message.ShouldContain(text);
    }

    // FDW-10829: a login with rights on the server takes no script on any route, also when it must take the role first.
    [Theory]
    [InlineData("superuser")]
    [InlineData("pg_read_server_files")]
    [InlineData("pg_write_server_files")]
    [InlineData("pg_execute_server_program")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AScriptOfALoginWithRightsOnTheServerIsRefused(string right)
    {
        await Start();
        await Exec(string.Equals(right, "superuser", StringComparison.Ordinal)
            ? $"ALTER ROLE {_schema} SUPERUSER"
            : $"ALTER ROLE {_schema} NOINHERIT; GRANT {right} TO {_schema}");
        var token = TestContext.Current.CancellationToken;
        using var connection = Connection(0, ScriptLogin());
        var script = Script(connection);

        var ran = await script.Execute(new ScriptRunCommand($"DELETE FROM {_schema}.line", []), token);
        var read = await script.Execute(new ScriptReadCommand("SELECT 1 AS one", [], null), token);
        var streamed = await script.Execute(new ScriptStreamCommand("SELECT 1 AS one", [], null), token);

        ran.Messages[0].Code.ShouldBe("PGSQL-100830");
        read.Messages[0].Code.ShouldBe("PGSQL-100830");
        streamed.Messages[0].Code.ShouldBe("PGSQL-100830");
        (await Count("line")).ShouldBe(1);
    }

    // FDW-10845: the whole name is one table name, double quotes included.
    [Theory]
    [InlineData("Insert")]
    [InlineData("Copy")]
    [InlineData("UnitOfWork")]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ANameThatClosesTheQuoteIsATableThatDoesNotExist(string route)
    {
        await Start();
        var row = new Dictionary<string, object?>(StringComparer.Ordinal) { ["id"] = 9 };

        var result = await Write(route, $"orders\" (id) VALUES (9); DELETE FROM {_schema}.line; --", row);

        result.IsFailure.ShouldBeTrue();
        result.Messages[0].Code.ShouldBe("PGSQL-30000");
        (await Count("line")).ShouldBe(1);
        (await Count("orders")).ShouldBe(2);
    }

    [Theory]
    [InlineData("Insert")]
    [InlineData("Copy")]
    [InlineData("UnitOfWork")]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ATableWithAQuoteInItsNameIsWritten(string route)
    {
        await Start();
        await Exec($"CREATE TABLE {_schema}.\"odd\"\"name\" (id int PRIMARY KEY)");

        var result = await Write(route, "odd\"name", new Dictionary<string, object?>(StringComparer.Ordinal) { ["id"] = 9 });

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        (await Count("\"odd\"\"name\"")).ShouldBe(1);
    }

    // Port 1 has no server, so this one runs without PostgreSQL.
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AServerThatCannotBeReachedIsAFailedQuery()
    {
        using var connection = Connection(0, "Host=127.0.0.1;Port=1;Username=x;Password=x;Database=x;Timeout=5");

        var result = await Script(connection).Execute(new ScriptRunCommand("SELECT 1", []), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Messages[0].Code.ShouldBe("PGSQL-71001");
    }

    private async Task<IGenericResult> Write(string route, string table, Dictionary<string, object?> row)
    {
        switch (route)
        {
            case "Insert":
            case "Copy":
                using (var connection = Connection(string.Equals(route, "Copy", StringComparison.Ordinal) ? 0 : 1000))
                {
                    return await connection.Execute<int>(Insert(row), Container(table, row.Keys), TestContext.Current.CancellationToken);
                }

            case "Script":
                using (var connection = Connection(0, ScriptLogin()))
                {
                    var values = string.Join(", ", row.Values.Select(value => value is null ? "NULL" : FormattableString.Invariant($"{value}")));
                    return await Script(connection).Execute(
                        new ScriptRunCommand($"INSERT INTO {_schema}.{table} ({string.Join(", ", row.Keys)}) VALUES ({values})", []),
                        TestContext.Current.CancellationToken);
                }

            default:
                await using (var unit = await Begin())
                {
                    var written = await unit.Execute<int>(Insert(row), Container(table, row.Keys), TestContext.Current.CancellationToken);
                    return written.IsSuccess ? await unit.Commit(TestContext.Current.CancellationToken) : written;
                }
        }
    }

    // Called first by every test that requires the server, so a round without it shows each one skipped.
    private async Task Start()
    {
        Assert.SkipUnless(!string.IsNullOrWhiteSpace(_server), $"{Variable} holds no PostgreSQL server: the tests of refused rows need one.");
        await Exec($"CREATE SCHEMA {_schema}");
        _started = true;
        await Exec($"""
            CREATE TABLE {_schema}.orders (id int PRIMARY KEY);
            CREATE TABLE {_schema}.line (
                id int PRIMARY KEY,
                order_id int NOT NULL REFERENCES {_schema}.orders (id),
                amount int NOT NULL CONSTRAINT ck_line_amount CHECK (amount > 0));
            CREATE TABLE {_schema}.late (id int PRIMARY KEY, order_id int NOT NULL REFERENCES {_schema}.orders (id) DEFERRABLE INITIALLY DEFERRED);
            CREATE TABLE {_schema}.kept (id int PRIMARY KEY, order_id int NOT NULL REFERENCES {_schema}.orders (id) ON DELETE RESTRICT);
            INSERT INTO {_schema}.orders VALUES (1), (2);
            INSERT INTO {_schema}.kept VALUES (1, 2);
            INSERT INTO {_schema}.line VALUES (1, 1, 1);
            CREATE ROLE {_schema} LOGIN PASSWORD '{_password}';
            GRANT ALL ON SCHEMA {_schema} TO {_schema};
            GRANT ALL ON ALL TABLES IN SCHEMA {_schema} TO {_schema};
            """);
    }

    private async Task<IDataConnectionTransaction> Begin()
    {
        var begun = await Connection(1000).BeginTransaction(TestContext.Current.CancellationToken);
        begun.IsSuccess.ShouldBeTrue(begun.CurrentMessage);
        return begun.Value.ShouldNotBeNull();
    }

    // An insert of more rows than maxSerialInsert is a COPY, so 0 makes every insert one.
    private PostgreSqlConnection Connection(int maxSerialInsert, string? server = null) =>
        new(NullLogger<PostgreSqlConnection>.Instance, new PostgreSqlConnectionConfiguration { MaxSerialInsert = maxSerialInsert }, new NpgsqlConnection(server ?? _server), "Fdw10612", 30)
        {
            TranslationSettings = new TranslationSettings(50),
        };

    private string ScriptLogin() => new NpgsqlConnectionStringBuilder(_server) { Username = _schema, Password = _password }.ConnectionString;

    private static PostgreSqlScriptConnection Script(PostgreSqlConnection connection) => new(connection);

    private static InsertCommand<IDictionary<string, object?>> Insert(Dictionary<string, object?> row) => new([row]);

    private IDataContainer Container(string table, IEnumerable<string> columns)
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
        container.Setup(c => c.Path).Returns(new PostgreSqlDatabasePath(null, _schema, table));
        container.Setup(c => c.Schema).Returns(schema.Object);
        container.Setup(c => c.ContainerType).Returns(containerType.Object);
        container.Setup(c => c.SupportedOperations).Returns(["Insert"]);
        return container.Object;
    }

    private async Task Exec(string sql)
    {
        await using var connection = new NpgsqlConnection(_server);
        await connection.OpenAsync(CancellationToken.None);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }

    private async Task<long> Count(string table)
    {
        await using var connection = new NpgsqlConnection(_server);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand($"SELECT count(*) FROM {_schema}.{table}", connection);
        return (await command.ExecuteScalarAsync(TestContext.Current.CancellationToken)).ShouldBeOfType<long>();
    }
}
