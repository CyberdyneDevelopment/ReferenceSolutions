using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Data.Abstractions;
using Fdw.Data.PostgreSql;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.PostgreSql;
using Fdw.Services.Connections.Sql;
using FdwReferenceConnections.PostgreSql;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Fdw.Services.Data.Tests.Pushdown;

/// <summary>
/// The shop in a schema of its own on a real PostgreSQL server (FDW-6969), created before the tests and dropped after them. The connection string comes
/// from <c>FDW_TEST_POSTGRESQL_CONNECTION</c>, a login that can create a schema and tables; when it is not set the tests report a visible skip.
/// </summary>
public sealed class PostgreSqlPushdownShop : PushdownShopStore
{
    /// <summary>The environment variable that holds the connection string.</summary>
    public const string ConnectionVariable = "FDW_TEST_POSTGRESQL_CONNECTION";

    private readonly string? _connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
    private readonly string _schema = $"p6969_{Guid.NewGuid():N}"[..14];

    /// <summary>Initializes a new instance of the <see cref="PostgreSqlPushdownShop"/> class, the shop of data store "Shop".</summary>
    public PostgreSqlPushdownShop()
        : base("Shop")
    {
    }

    /// <inheritdoc />
    public override bool Available => !string.IsNullOrWhiteSpace(_connectionString);

    /// <inheritdoc />
    public override string NotAvailable => $"Set {ConnectionVariable} to a dev PostgreSQL connection string to run the PostgreSQL pushdown equivalence tests.";

    /// <inheritdoc />
    protected override string WholeNumberType => "Int32";

    /// <inheritdoc />
    protected override async Task Create(CancellationToken cancellationToken)
    {
        await Exec($"CREATE SCHEMA \"{_schema}\"", cancellationToken);
        foreach (var statement in Statements(table => $"\"{_schema}\".\"{table}\"", column => $"\"{column}\"", "integer", "varchar(50)"))
        {
            await Exec(statement, cancellationToken);
        }
    }

    /// <inheritdoc />
    protected override async Task<IDataConnection> Connect(CancellationToken cancellationToken)
    {
        var npgsql = new NpgsqlConnection(_connectionString);
        await npgsql.OpenAsync(cancellationToken);
        return new PostgreSqlConnection(NullLogger<PostgreSqlConnection>.Instance, new PostgreSqlConnectionConfiguration(), npgsql, "Shop", 30)
        {
            TranslationSettings = new TranslationSettings(50),
        };
    }

    /// <inheritdoc />
    protected override async Task Drop(CancellationToken cancellationToken) =>
        await Exec($"DROP SCHEMA IF EXISTS \"{_schema}\" CASCADE", cancellationToken);

    /// <inheritdoc />
    protected override IPath PathOf(string table) => new PostgreSqlDatabasePath(null, _schema, table);

    private async Task Exec(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
