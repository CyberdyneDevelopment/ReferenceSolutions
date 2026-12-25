using System.Globalization;
using Fdw.Data.DataStores.SqlServer;
using Fdw.Data.Abstractions;
using Fdw.Data.DataStores.SqlServer.Catalog;
using Fdw.Data.SchemaImporters.Abstractions.Configuration;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>
/// FDW-5950, the golden comparison of FDW-5876, as FDW-5951 left it: the schema importer, given the NAME of a configured connection (its
/// <c>source</c> is never a connection string any more), returns what the catalog importer returns when it reads the same connection directly. The
/// SqlClient importer this once compared against is gone (FDW-5951): the importer is a wrapper over the catalog importer, so equality proves the
/// wrapper resolves the connection it is given and adds nothing. What pins the output itself is the list of shapes the first test asserts on its
/// scratch database. The comparison against the SqlClient importer passed once, before it was removed (FDW-5876). Skipped unless FDW_GOLDEN_SQLSERVER names a SQL Server (an ADO.NET connection string
/// of a login that may create and drop a database): build-agent starts a throwaway SQL Server container for the run, sets the variable for that run
/// only and removes the container afterwards. The test makes its own scratch database in it and drops it. Ids are ignored: both importers mint
/// Guid.NewGuid() for every path, container and field.
/// A second test (FDW-5951) runs the same comparison on a REAL database already in the server, named by FDW_GOLDEN_SQLSERVER_DATABASE, for example
/// a real FDW database's DDL that build-agent deployed into the throwaway container. Both tests report how many paths, containers and fields were
/// compared.
/// </summary>
public sealed class SqlServerSchemaImporterGoldenTests
{
    private const string Variable = "FDW_GOLDEN_SQLSERVER";
    private const string DatabaseVariable = "FDW_GOLDEN_SQLSERVER_DATABASE";

    // One column of each of these types, nullable and not null, in the table of types.
    private static readonly string[] DataTypes =
    [
        "bigint", "int", "smallint", "tinyint", "bit", "decimal(18,4)", "numeric(10,2)", "money", "smallmoney", "float", "real",
        "date", "datetime", "datetime2", "datetimeoffset", "smalldatetime", "time", "char(10)", "varchar(50)", "varchar(max)", "nchar(10)",
        "nvarchar(50)", "nvarchar(max)", "uniqueidentifier", "binary(8)", "varbinary(100)", "varbinary(max)", "xml",
    ];

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public async Task TheImporterGivenAConnectionNameReturnsWhatTheCatalogImporterReturnsForTheSameDatabase()
    {
        var variable = Environment.GetEnvironmentVariable(Variable);
        Assert.SkipUnless(!string.IsNullOrWhiteSpace(variable), $"{Variable} names no SQL Server: the golden comparison needs a throwaway server (FDW-5950).");

        var server = new SqlConnectionStringBuilder(variable);
        var scratch = "zz_fdw5876_golden_" + Guid.NewGuid().ToString("N")[..12];
        var cancellationToken = TestContext.Current.CancellationToken;

        await Execute(server.ConnectionString, [$"CREATE DATABASE [{scratch}]"], cancellationToken);
        try
        {
            var database = new SqlConnectionStringBuilder(server.ConnectionString) { InitialCatalog = scratch };
            foreach (var batch in SchemaBatches())
            {
                await Execute(database.ConnectionString, [batch], cancellationToken);
            }

            var (oldLines, newLines) = await Compare(server, scratch, cancellationToken);

            // The comparison is not vacuous: the scratch database's shapes are in what the importer returned.
            oldLines.ShouldContain("  container Orders Table");
            oldLines.ShouldContain("  container Lines Table");
            oldLines.ShouldContain("  container OrderTotals View");
            oldLines.ShouldContain("  container GetOrders StoredProcedure");
            oldLines.ShouldContain("  container Types Table");
            oldLines.Any(l => l.Contains(" Id ", StringComparison.Ordinal) && l.Contains("system=True", StringComparison.Ordinal)).ShouldBeTrue();
            oldLines.Any(l => l.Contains(" Doubled ", StringComparison.Ordinal) && l.Contains("system=True", StringComparison.Ordinal)).ShouldBeTrue();

            newLines.ShouldBe(oldLines);
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await Execute(
                server.ConnectionString,
                [$"ALTER DATABASE [{scratch}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE", $"DROP DATABASE [{scratch}]"],
                CancellationToken.None);
        }
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public async Task TheImporterGivenAConnectionNameReturnsWhatTheCatalogImporterReturnsForARealDatabaseAlreadyInTheServer()
    {
        var variable = Environment.GetEnvironmentVariable(Variable);
        var name = Environment.GetEnvironmentVariable(DatabaseVariable);
        Assert.SkipUnless(
            !string.IsNullOrWhiteSpace(variable) && !string.IsNullOrWhiteSpace(name),
            $"{Variable} and {DatabaseVariable} name no server and database: the real-shape comparison needs a database deployed into the throwaway server (FDW-5951).");

        var (oldLines, newLines) = await Compare(new SqlConnectionStringBuilder(variable), name, TestContext.Current.CancellationToken);

        // Not vacuous: the real database has containers, so two empty results cannot pass.
        oldLines.Count(l => l.StartsWith("  container ", StringComparison.Ordinal)).ShouldBeGreaterThan(0);
        newLines.ShouldBe(oldLines);
    }

    // The schema importer given the connection's NAME and the catalog importer given the connection itself, on the same database of the same server,
    // flattened for comparison. Reports how many paths, containers and fields were compared. The first element is the importer's, the second the catalog importer's.
    private static async Task<(List<string> Old, List<string> New)> Compare(SqlConnectionStringBuilder server, string database, CancellationToken cancellationToken)
    {
        var options = new SchemaImporterOptions { IncludeExtendedProperties = false };

        var created = new MsSqlConnectionFactory(NullLogger<MsSqlConnectionFactory>.Instance, NullLogger<MsSqlConnection>.Instance)
        {
            DefaultMaxParametersBeforeTempTable = 50,
            DefaultProbeTimeoutSeconds = 5,
            DefaultSessionContextApplyTimeoutSeconds = 5,
            DefaultBulkCopyBatchSize = 1000,
            DefaultBulkCopyTimeoutSeconds = 300,
            DefaultBulkCopyTableLock = false,
        }.Create(
            new MsSqlConnectionConfiguration
            {
                Name = "Golden",
                Server = server.DataSource.Split(',')[0],
                Port = server.DataSource.Contains(',', StringComparison.Ordinal)
                    ? int.Parse(server.DataSource.Split(',')[1], CultureInfo.InvariantCulture)
                    : 1433,
                Database = database,
                AuthenticationType = "SqlAuth",
                AdditionalProperties = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Username"] = server.UserID,
                    ["SecretKeyName"] = "Golden",
                    ["SecretManagerName"] = "Golden",
                },
                Encrypt = server.Encrypt != SqlConnectionEncryptOption.Optional,
                TrustServerCertificate = server.TrustServerCertificate,
                // The importer reads each table with several commands: a sign-in for each took the comparison of a real database past the round's time limit.
                EnableConnectionPooling = true,
                MaxPoolSize = 100,
                DefaultSchema = "dbo",
                MaxSerialInsert = 1000,
                CommandTimeoutSeconds = 60,
                ConnectionTimeoutSeconds = 30,
            },
            resolvedSecret: server.Password);
        created.IsSuccess.ShouldBeTrue(created.CurrentMessage);
        var connection = created.Value.ShouldBeOfType<MsSqlConnection>();

        // The importer takes a connection NAME (FDW-5951): a strict provider resolves "Golden" to the connection built above, and nothing else.
        var provider = new Mock<IDataConnectionProvider>(MockBehavior.Strict);
        provider.Setup(p => p.Get("Golden", It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<IDataConnection>.Success(connection));
        var old = await new SqlServerSchemaImporter(NullLogger<SqlServerSchemaImporter>.Instance)
            .Import("Golden", new SchemaImporterOptions { IncludeExtendedProperties = false, ConnectionProvider = provider.Object }, cancellationToken);
        old.IsSuccess.ShouldBeTrue(old.CurrentMessage);

        var reader = new SqlServerCatalogReader(connection, NullLogger<SqlServerCatalogReader>.Instance);
        var imported = await new SqlServerCatalogImporter(reader, NullLogger<SqlServerCatalogImporter>.Instance)
            .Import(options, cancellationToken);
        imported.IsSuccess.ShouldBeTrue(imported.CurrentMessage);

        var oldLines = Flatten(old.Value.ShouldNotBeNull());
        var newLines = Flatten(imported.Value.ShouldNotBeNull());
        TestContext.Current.SendDiagnosticMessage(
            $"golden comparison of database '{database}': old {Count(oldLines, "path ")} paths, {Count(oldLines, "  container ")} containers, {Count(oldLines, "    field ")} fields; "
            + $"new {Count(newLines, "path ")} paths, {Count(newLines, "  container ")} containers, {Count(newLines, "    field ")} fields");
        return (oldLines, newLines);
    }

    private static int Count(List<string> lines, string prefix) => lines.Count(l => l.StartsWith(prefix, StringComparison.Ordinal));

    // Everything the importers read, one batch each (CREATE SCHEMA, VIEW and PROCEDURE must each be the only statement of their batch).
    private static IEnumerable<string> SchemaBatches()
    {
        yield return "CREATE SCHEMA gold";
        yield return "CREATE TABLE dbo.Orders (Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Orders PRIMARY KEY, Total decimal(18,2) NULL, Note nvarchar(200) NULL, Doubled AS (Id * 2))";
        yield return "CREATE TABLE gold.Lines (OrderId int NOT NULL, LineNumber int NOT NULL, Qty int NOT NULL, CONSTRAINT PK_Lines PRIMARY KEY (OrderId, LineNumber))";
        yield return "CREATE TABLE dbo.Plain (Name nvarchar(50) NOT NULL, Marker int NULL)";
        yield return $"CREATE TABLE dbo.Types ({string.Join(", ", DataTypes.SelectMany((t, i) => new[] { $"c{i}_null {t} NULL", $"c{i}_notnull {t} NOT NULL" }))})";
        yield return "CREATE VIEW dbo.OrderTotals AS SELECT OrderId = Id, Total FROM dbo.Orders";
        yield return "CREATE PROCEDURE dbo.GetOrders @Customer nvarchar(50), @Max int = 10, @Count int OUTPUT AS BEGIN SET NOCOUNT ON; SET @Count = 0; END";
    }

    private static async Task Execute(string connectionString, IEnumerable<string> statements, CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(connectionString);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            foreach (var statement in statements)
            {
                var command = new SqlCommand(statement, connection);
                await using (command.ConfigureAwait(false))
                {
                    await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }
            }
        }
    }

    // Everything that is compared and nothing that is not: names, types, ordinals, nullability, IsSystemProvided and the container type of
    // every path, container and field, in the order the importer made them. Ids are left out.
    private static List<string> Flatten(DataStoreImplementationConfiguration store)
    {
        var lines = new List<string> { $"store {store.Name} {store.Implementation}" };
        foreach (var path in store.Paths)
        {
            lines.Add($"path {path.Name} {path.PathType} [{path.PathValue}]");
            foreach (var container in path.Containers)
            {
                lines.Add($"  container {container.Name} {container.TypeId}");
                foreach (var field in container.Fields)
                {
                    lines.Add($"    field {field.Ordinal} {field.Name} {field.DataType} nullable={field.IsNullable} system={field.IsSystemProvided}");
                }
            }
        }

        return lines;
    }
}
