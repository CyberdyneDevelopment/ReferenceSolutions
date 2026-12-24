using System;
using System.Threading.Tasks;
using Fdw.Data.MsSql;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Connections.Sql;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests.RealMsSql;

/// <summary>
/// Gives the DDL execution tests a real SQL Server (FDW-3617): one schema of their own, created before the tests and dropped, with every table
/// in it, after them. Nothing outside that schema is read, written or dropped.
/// </summary>
/// <remarks>
/// The connection string comes from the <c>FDW_TEST_MSSQL_CONNECTION</c> environment variable, a login that can create schemas and tables. When it
/// is not set a test reports a visible skip, never a silent pass.
/// </remarks>
public sealed class RealMsSqlDdlFixture : IAsyncLifetime
{
    private readonly string? _connectionString = Environment.GetEnvironmentVariable(RealMsSqlKeysFixture.ConnectionVariable);

    /// <summary>Gets the schema the tests create their tables in.</summary>
    public string Schema { get; } = $"d3617_{Guid.NewGuid():N}"[..14];

    /// <summary>Skips the calling test visibly when no SQL Server was configured.</summary>
    public void RequireDatabase()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
            Assert.Skip($"Set {RealMsSqlKeysFixture.ConnectionVariable} to a dev SQL Server connection string to run the real-MsSql DDL execution tests.");
    }

    /// <summary>Runs <paramref name="sql"/> as the configured login.</summary>
    public async Task Exec(string sql)
    {
        RequireDatabase();
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Runs <paramref name="sql"/> as the configured login and answers its first value.</summary>
    public async Task<object?> Scalar(string sql)
    {
        RequireDatabase();
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(sql, connection);
        return await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Builds the connection the DDL runs on, as the configured login.</summary>
    public MsSqlConnection Connect() => new(
        NullLogger<MsSqlConnection>.Instance,
        new MsSqlConnectionConfiguration(),
        _connectionString!,
        commandTimeoutSeconds: 30,
        authenticationContextAccessor: null)
    {
        TranslationSettings = new TranslationSettings(50),
        ProbeTimeoutSeconds = 5,
        SessionContextApplyTimeoutSeconds = 5,
        BulkCopySettings = new MsSqlBulkCopySettings(1000, 300, TableLock: false),
    };

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
            return;

        await Exec($"CREATE SCHEMA [{Schema}]");
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
            return;

        // Every table the tests made, whatever its name, then the schema.
        await Exec(
            "DECLARE @drop NVARCHAR(MAX) = N''; "
            + $"SELECT @drop += N'DROP TABLE ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) + N';' FROM sys.tables WHERE schema_id = SCHEMA_ID(N'{Schema}'); "
            + "EXEC sp_executesql @drop;");
        await Exec($"DROP SCHEMA IF EXISTS [{Schema}]");
    }
}
