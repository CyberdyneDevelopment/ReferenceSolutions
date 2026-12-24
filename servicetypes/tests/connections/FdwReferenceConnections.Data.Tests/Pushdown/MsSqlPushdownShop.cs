using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Data.Abstractions;
using Fdw.Data.MsSql;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Sql;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fdw.Services.Data.Tests.Pushdown;

/// <summary>
/// The shop in a schema of its own on a real SQL Server (FDW-6969), created before the tests and dropped after them. The connection string comes from
/// <c>FDW_TEST_MSSQL_CONNECTION</c>, a login that can create a schema and tables; when it is not set the tests report a visible skip.
/// </summary>
public sealed class MsSqlPushdownShop : PushdownShopStore
{
    /// <summary>The environment variable that holds the connection string.</summary>
    public const string ConnectionVariable = "FDW_TEST_MSSQL_CONNECTION";

    private readonly string? _connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
    private readonly string _schema = $"p6969_{Guid.NewGuid():N}"[..14];

    /// <summary>Initializes a new instance of the <see cref="MsSqlPushdownShop"/> class, the shop of data store "Shop".</summary>
    public MsSqlPushdownShop()
        : base("Shop")
    {
    }

    /// <inheritdoc />
    public override bool Available => !string.IsNullOrWhiteSpace(_connectionString);

    /// <inheritdoc />
    public override string NotAvailable => $"Set {ConnectionVariable} to a dev SQL Server connection string to run the SQL Server pushdown equivalence tests.";

    /// <inheritdoc />
    protected override string WholeNumberType => "Int32";

    /// <inheritdoc />
    protected override async Task Create(CancellationToken cancellationToken)
    {
        await Exec($"CREATE SCHEMA [{_schema}]", cancellationToken);
        foreach (var statement in Statements(table => $"[{_schema}].[{table}]", column => $"[{column}]", "INT", "VARCHAR(50)"))
        {
            await Exec(statement, cancellationToken);
        }
    }

    /// <inheritdoc />
    protected override Task<IDataConnection> Connect(CancellationToken cancellationToken) =>
        Task.FromResult<IDataConnection>(new MsSqlConnection(NullLogger<MsSqlConnection>.Instance, new MsSqlConnectionConfiguration(), _connectionString ?? string.Empty, commandTimeoutSeconds: 30, authenticationContextAccessor: null)
        {
            TranslationSettings = new TranslationSettings(50),
            ProbeTimeoutSeconds = 5,
            SessionContextApplyTimeoutSeconds = 5,
            BulkCopySettings = new MsSqlBulkCopySettings(1000, 300, TableLock: false),
        });

    /// <inheritdoc />
    protected override async Task Drop(CancellationToken cancellationToken)
    {
        foreach (var (table, _, _) in Tables)
        {
            await Exec($"DROP TABLE IF EXISTS [{_schema}].[{table}]", cancellationToken);
        }

        await Exec($"DROP SCHEMA IF EXISTS [{_schema}]", cancellationToken);
    }

    /// <inheritdoc />
    protected override IPath PathOf(string table) => new DatabasePath(string.Empty, _schema, table);

    private async Task Exec(string sql, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
