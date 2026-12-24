using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fdw.Data.MsSql;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Connections.Sql;
using Fdw.Services.Connections.MsSql.Discovery;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests.RealMsSql;

/// <summary>
/// Gives the key-discovery tests a real SQL Server (FDW-6309): two schemas of their own, with the keys the tests read, created before the
/// tests and dropped after them. Nothing outside those schemas is read, written or dropped.
/// </summary>
/// <remarks>
/// The connection string comes from the <c>FDW_TEST_MSSQL_CONNECTION</c> environment variable, a login that can create schemas and tables
/// (and, for the restricted-login test, a login and a user). When it is not set a test reports a visible skip, never a silent pass.
/// </remarks>
public sealed class RealMsSqlKeysFixture : IAsyncLifetime
{
    /// <summary>The environment variable that holds the connection string.</summary>
    public const string ConnectionVariable = "FDW_TEST_MSSQL_CONNECTION";

    private readonly string? _connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);

    /// <summary>Gets the schema holding the tables that reference others and the tables with no key.</summary>
    public string Sales { get; } = $"k6309s_{Guid.NewGuid():N}"[..14];

    /// <summary>Gets the second schema, which a foreign key of the first points into.</summary>
    public string Reference { get; } = $"k6309r_{Guid.NewGuid():N}"[..14];

    /// <summary>Gets the name of the SQL login the restricted-login test creates.</summary>
    public string RestrictedLogin { get; } = $"k6309_{Guid.NewGuid():N}"[..14];

    /// <summary>Gets the password of that login: random, used once, and never written anywhere.</summary>
    public string RestrictedPassword { get; } = $"Aa1!{Guid.NewGuid():N}";

    /// <summary>Skips the calling test visibly when no SQL Server was configured.</summary>
    public void RequireDatabase()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
            Assert.Skip($"Set {ConnectionVariable} to a dev SQL Server connection string to run the real-MsSql key discovery tests.");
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

    /// <summary>Builds the connection a discovery runs through, as the configured login.</summary>
    public MsSqlConnection Connect() => ConnectionFor(_connectionString!);

    /// <summary>Builds the connection a discovery runs through, as the restricted login.</summary>
    public MsSqlConnection ConnectRestricted()
    {
        var builder = new SqlConnectionStringBuilder(_connectionString)
        {
            IntegratedSecurity = false,
            UserID = RestrictedLogin,
            Password = RestrictedPassword,
            // Why no pool: a pooled connection of this login outlives the test and stays logged in, and SQL Server refuses to drop a login that is
            // logged in ("Could not drop login ... as the user is currently logged in"), so DisposeAsync threw and the project exited non-zero
            // with every test passing (batch 7 RST full step). Unpooled, the connection closes when the discovery is done with it.
            Pooling = false,
        };
        return ConnectionFor(builder.ConnectionString);
    }

    /// <summary>Discovery options that read the given schemas, with foreign keys.</summary>
    public static SchemaDiscoveryOptions Options(params string[] schemas) => new()
    {
        ExcludedSchemas = [],
        IncludeOnlySchemas = schemas,
        DiscoverViews = false,
        DiscoverIndexes = false,
        DiscoverForeignKeys = true,
        DiscoverDescriptions = false,
    };

    private static MsSqlConnection ConnectionFor(string connectionString) => new(
        NullLogger<MsSqlConnection>.Instance,
        new MsSqlConnectionConfiguration(),
        connectionString,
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

        // PRIMARY KEY (LineNo, OrderId) lists the columns in the opposite order to the table, so a test that reads the key in key
        // order, not in column order, can tell the two apart.
        await Exec($"CREATE SCHEMA [{Sales}]");
        await Exec($"CREATE SCHEMA [{Reference}]");
        await Exec($"CREATE TABLE [{Reference}].[Zone] (Code VARCHAR(10) NOT NULL, Name VARCHAR(50) NULL, CONSTRAINT PK_Zone PRIMARY KEY (Code))");
        await Exec($"CREATE TABLE [{Sales}].[Customer] (Id INT NOT NULL, Name VARCHAR(50) NULL, CONSTRAINT PK_Customer PRIMARY KEY (Id))");
        await Exec(
            $"CREATE TABLE [{Sales}].[OrderLine] (OrderId INT NOT NULL, [LineNo] INT NOT NULL, Qty INT NULL, "
            + "CONSTRAINT PK_OrderLine PRIMARY KEY ([LineNo], OrderId))");
        await Exec(
            $"CREATE TABLE [{Sales}].[Shipment] (Id INT NOT NULL, CustomerId INT NULL, OrderId INT NULL, [LineNo] INT NULL, CONSTRAINT PK_Shipment PRIMARY KEY (Id), "
            + $"CONSTRAINT FK_Shipment_Customer FOREIGN KEY (CustomerId) REFERENCES [{Sales}].[Customer] (Id), "
            + $"CONSTRAINT FK_Shipment_Line FOREIGN KEY ([LineNo], OrderId) REFERENCES [{Sales}].[OrderLine] ([LineNo], OrderId))");
        await Exec(
            $"CREATE TABLE [{Sales}].[Price] (RowId INT NOT NULL, ZoneCode VARCHAR(10) NULL, CONSTRAINT PK_Price PRIMARY KEY (RowId), "
            + $"CONSTRAINT FK_Price_Zone FOREIGN KEY (ZoneCode) REFERENCES [{Reference}].[Zone] (Code))");
        await Exec($"CREATE TABLE [{Sales}].[Journal] (Message VARCHAR(50) NULL)");
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
            return;

        // The login and its user first, then the tables in an order foreign keys allow, then the schemas.
        await Exec($"IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'{RestrictedLogin}') DROP USER [{RestrictedLogin}]");
        await Exec($"IF EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'{RestrictedLogin}') DROP LOGIN [{RestrictedLogin}]");
        foreach (var table in new[] { $"[{Sales}].[Shipment]", $"[{Sales}].[Price]", $"[{Sales}].[OrderLine]", $"[{Sales}].[Customer]", $"[{Sales}].[Journal]", $"[{Reference}].[Zone]" })
            await Exec($"DROP TABLE IF EXISTS {table}");
        await Exec($"DROP SCHEMA IF EXISTS [{Sales}]");
        await Exec($"DROP SCHEMA IF EXISTS [{Reference}]");
    }
}
