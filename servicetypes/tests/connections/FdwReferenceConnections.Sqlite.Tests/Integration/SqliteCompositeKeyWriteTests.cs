using Fdw.Data.Sqlite;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fdw.Commands.Data;
using Fdw.Data;
using Fdw.Data.Abstractions;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;
using Fdw.Schema;

namespace FdwReferenceConnections.Sqlite.Tests.Integration;

/// <summary>
/// On a table whose primary key is two columns, a write that falls back to the key matches the WHOLE key (FDW-6309): it changes
/// exactly the one row, or it is refused. Matching on the first column alone would change every row that shares that value. Run
/// against a real SQLite file database.
/// </summary>
[Collection(nameof(SqliteTestCollection))]
public sealed class SqliteCompositeKeyWriteTests : IAsyncLifetime
{
    private static readonly string DbPath = Path.Combine(Path.GetTempPath(), "fdw-sqlite-composite-key-tests.db");

    private readonly SqliteConnectionFactory _factory = new(
        NullLogger<SqliteConnectionFactory>.Instance,
        NullLogger<SqliteConnection>.Instance) { DefaultMaxParametersBeforeTempTable = 50 };

    private readonly SqliteConnectionConfiguration _config = new()
    {
        Cache = "Default",
        AuthenticationType = "None",
        DataSource = DbPath,
        Mode = "ReadWriteCreate",
        DefaultTimeout = 30,
    };

    private IDataConnection _connection = null!;

    public async ValueTask InitializeAsync()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(DbPath)) File.Delete(DbPath);

        // The table and its rows are set up with direct ADO (DDL and fixtures, not an FDW data operation).
        using var ado = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={DbPath}");
        await ado.OpenAsync().ConfigureAwait(false);
        using var command = ado.CreateCommand();
        command.CommandText =
            "CREATE TABLE order_lines (order_id TEXT NOT NULL, line_no TEXT NOT NULL, qty INTEGER NOT NULL, PRIMARY KEY (order_id, line_no));"
            + "INSERT INTO order_lines VALUES ('A', '1', 1), ('A', '2', 2), ('B', '1', 3);";
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);

        var created = _factory.Create(_config, resolvedSecret: null);
        created.IsSuccess.ShouldBeTrue();
        _connection = (IDataConnection)created.Value!;
    }

    public ValueTask DisposeAsync()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(DbPath))
            File.Delete(DbPath);
        return ValueTask.CompletedTask;
    }

    private static IDataContainer Container()
    {
        var fields = new[] { Field("order_id"), Field("line_no"), Field("qty") };
        var schema = new Mock<IContainerSchema>();
        schema.Setup(s => s.Fields).Returns(fields);
        schema.Setup(s => s.GetReturnedFields(It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>())).Returns(fields);

        var container = new Mock<IDataContainer>();
        container.Setup(c => c.Name).Returns("order_lines");
        container.As<IStorageContainer>().Setup(c => c.Path).Returns(new SqliteDatabasePath("order_lines"));
        container.Setup(c => c.Schema).Returns(schema.Object);
        container.Setup(c => c.Metadata).Returns(new Dictionary<string, object>(System.StringComparer.Ordinal));
        container.Setup(c => c.Keys).Returns(TestPrimaryKeys.On("order_id", "line_no"));
        container.Setup(c => c.ReferencingKeys)
            .Returns(GenericResult<IReadOnlyList<ReferencingKeyBinding>>.Success([]));
        return container.Object;
    }

    private static IField Field(string name)
    {
        var field = new Mock<IField>();
        field.Setup(f => f.Name).Returns(name);
        field.Setup(f => f.FieldType).Returns(new SimpleFieldType { TypeName = "Object", ClrType = typeof(object) });
        field.Setup(f => f.IsIdentity).Returns(false);
        field.Setup(f => f.IsComputed).Returns(false);
        field.Setup(f => f.IsSystemProvided).Returns(false);
        field.Setup(f => f.Role).Returns(DatumTypes.NotYetTyped);
        return field.Object;
    }

    private static async Task<List<(string Order, string Line, long Qty)>> Rows()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        using var ado = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={DbPath}");
        await ado.OpenAsync().ConfigureAwait(false);
        using var command = ado.CreateCommand();
        command.CommandText = "SELECT order_id, line_no, qty FROM order_lines ORDER BY order_id, line_no";
        using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        var rows = new List<(string, string, long)>();
        while (await reader.ReadAsync().ConfigureAwait(false))
            rows.Add((reader.GetString(0), reader.GetString(1), reader.GetInt64(2)));
        return rows;
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AnUpdateWithNoFilterChangesExactlyTheRowOfTheWholeKey()
    {
        var result = await _connection.Execute<int>(
            new UpdateCommand<LineRow>(new LineRow { order_id = "A", line_no = "2", qty = 99 }),
            Container(),
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        result.Value.ShouldBe(1);
        (await Rows()).ShouldBe(new[] { ("A", "1", 1L), ("A", "2", 99L), ("B", "1", 3L) });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AnUpdateWhoseRecordLacksAPartOfTheKeyIsRefusedAndTouchesNoRow()
    {
        var result = await _connection.Execute<int>(
            new UpdateCommand<PartialLineRow>(new PartialLineRow { order_id = "A", qty = 99 }),
            Container(),
            TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        (await Rows()).ShouldBe(new[] { ("A", "1", 1L), ("A", "2", 2L), ("B", "1", 3L) });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ADeleteThatStatesNoRowsIsRefusedAndTouchesNoRow()
    {
        var result = await _connection.Execute<int>(new DeleteCommand(), Container(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeFalse();
        (await Rows()).Count.ShouldBe(3);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ADeleteWhoseFilterNamesTheWholeKeyDeletesExactlyThatRow()
    {
        var filter = new FilterExpression
        {
            Root = new FilterGroup
            {
                Operator = LogicalOperator.And,
                Nodes =
                [
                    new FilterCondition { PropertyName = "order_id", Operator = FilterOperators.ByName("Equal"), Value = "A" },
                    new FilterCondition { PropertyName = "line_no", Operator = FilterOperators.ByName("Equal"), Value = "2" },
                ],
            },
        };

        var result = await _connection.Execute<int>(new DeleteCommand { Filter = filter }, Container(), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        result.Value.ShouldBe(1);
        (await Rows()).ShouldBe(new[] { ("A", "1", 1L), ("B", "1", 3L) });
    }

    private sealed class LineRow
    {
        public string? order_id { get; set; }
        public string? line_no { get; set; }
        public int qty { get; set; }
    }

    private sealed class PartialLineRow
    {
        public string? order_id { get; set; }
        public int qty { get; set; }
    }
}
