using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Data.Abstractions;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.EtlGateway;
using FdwReferenceConnections.MsSql;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Script.Tests.Integration;

/// <summary>
/// The maintenance commands on a real SQL Server (FDW-10372). Skipped unless FDW_GOLDEN_SQLSERVER holds the connection string of a throwaway
/// server whose login is <c>sysadmin</c>; each test makes its own scratch database and drops it.
/// </summary>
[Collection(nameof(ScriptTestCollection))]
public sealed class MsSqlMaintenanceTests : IAsyncDisposable
{
    private const string Variable = "FDW_GOLDEN_SQLSERVER";
    private const string DeclaredStore = "OperationsDb";

    private static readonly DateTimeOffset Cutoff = new(2026, 7, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly string? _server = Environment.GetEnvironmentVariable(Variable);
    private readonly string _database = $"fdw10372_{Guid.NewGuid():N}"[..20];
    private bool _started;

    private string BackupPath => $"/var/opt/mssql/data/{_database}";

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (!_started)
            return;

        await Exec("master", $"ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE");
        await Exec("master", $"DROP DATABASE [{_database}]");
        await Exec("master", $"EXEC sys.xp_delete_files N'{BackupPath}*'");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AnIndexIsReorganizedOrRebuiltByItsFragmentation()
    {
        await Start();
        // Rows of half a page under a random key leave nearly every page out of order.
        await Exec(_database, "CREATE TABLE dbo.Shuffled (Id uniqueidentifier NOT NULL CONSTRAINT PK_Shuffled PRIMARY KEY CLUSTERED, Filler char(3000) NOT NULL)");
        await Exec(_database, "INSERT INTO dbo.Shuffled SELECT TOP (600) NEWID(), 'x' FROM sys.all_columns");
        await Exec(_database, "INSERT INTO dbo.Shuffled SELECT TOP (600) NEWID(), 'x' FROM sys.all_columns");
        MaintainedObject[] tables = [new("dbo", "Shuffled")];

        var small = await Run(new RebuildIndexesCommand(false, tables, 10, 100, 1000000, null));
        var reorganized = await Run(new RebuildIndexesCommand(false, tables, 10, 100, 1, null));
        await Exec(_database, "INSERT INTO dbo.Shuffled SELECT TOP (1200) NEWID(), 'x' FROM sys.all_columns");
        var rebuilt = await Run(new RebuildIndexesCommand(true, [], 5, 5, 1, null));
        var again = await Run(new RebuildIndexesCommand(false, tables, 5, 5, 1, null));

        small.Actions.ShouldBeEmpty();
        reorganized.Actions.ShouldHaveSingleItem().ShouldBe(new MaintenanceAction("dbo.Shuffled.PK_Shuffled", "Reorganize"));
        rebuilt.Actions.ShouldHaveSingleItem().ShouldBe(new MaintenanceAction("dbo.Shuffled.PK_Shuffled", "Rebuild"));
        again.Actions.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task StatisticsAreUpdatedAndAMissingTableRunsNothing()
    {
        await Start();
        await Exec(_database, "CREATE TABLE dbo.[Odd ]] name] (Id int NOT NULL PRIMARY KEY)");
        await Exec(_database, "INSERT INTO dbo.[Odd ]] name] VALUES (1)");
        var odd = new MaintainedObject("dbo", "Odd ] name");

        var missing = await Connection().Execute(
            new UpdateStatisticsCommand(false, [odd, new MaintainedObject("dbo", "Missing")], null), TestContext.Current.CancellationToken);
        var before = await Scalar<int>("SELECT COUNT(*) FROM sys.stats WHERE object_id = OBJECT_ID('dbo.[Odd ]] name]') AND STATS_DATE(object_id, stats_id) IS NOT NULL");
        var updated = await Run(new UpdateStatisticsCommand(false, [odd], null));
        var after = await Scalar<int>("SELECT COUNT(*) FROM sys.stats WHERE object_id = OBJECT_ID('dbo.[Odd ]] name]') AND STATS_DATE(object_id, stats_id) IS NOT NULL");

        missing.IsFailure.ShouldBeTrue();
        missing.CurrentMessage.ShouldNotBeNull().ShouldContain("dbo.Missing does not exist");
        before.ShouldBe(0);
        updated.Actions.ShouldHaveSingleItem().ShouldBe(new MaintenanceAction("dbo.Odd ] name", "UpdateStatistics"));
        after.ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task TheLogIsBackedUpToTheDestinationUnlessTheDatabaseKeepsNone()
    {
        await Start();
        await Exec("master", $"ALTER DATABASE [{_database}] SET RECOVERY FULL");
        await Exec("master", $"BACKUP DATABASE [{_database}] TO DISK = N'{BackupPath}.bak'");

        var backup = await Run(new BackUpLogCommand($"{BackupPath}.trn", new MaintenanceTimeout(TimeSpan.FromMinutes(1), "a test")));
        var recorded = await Scalar<int>($"SELECT COUNT(*) FROM msdb.dbo.backupset WHERE database_name = N'{_database}' AND type = 'L'");
        await Exec("master", $"ALTER DATABASE [{_database}] SET RECOVERY SIMPLE");
        var refused = await Connection().Execute(new BackUpLogCommand($"{BackupPath}.trn", null), TestContext.Current.CancellationToken);

        backup.Actions.ShouldHaveSingleItem().ShouldBe(new MaintenanceAction(_database, "BackUpLog"));
        recorded.ShouldBe(1);
        refused.IsFailure.ShouldBeTrue();
        refused.CurrentMessage.ShouldNotBeNull().ShouldContain("simple recovery model");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public async Task TheErrorLogIsCycledByTheServerOrByTheStatedProcedure()
    {
        await Start();
        await Exec(_database, "CREATE TABLE dbo.Cycled (At datetime2 NOT NULL)");
        await Exec(_database, "CREATE PROCEDURE dbo.CycleLog AS INSERT INTO dbo.Cycled VALUES (SYSUTCDATETIME())");

        var server = await Run(new CycleErrorLogCommand(null, null));
        var procedure = await Run(new CycleErrorLogCommand(new MaintainedObject("dbo", "CycleLog"), null));
        var missing = await Connection().Execute(new CycleErrorLogCommand(new MaintainedObject("dbo", "Missing"), null), TestContext.Current.CancellationToken);

        server.Actions.ShouldHaveSingleItem().Action.ShouldBe("CycleErrorLog");
        procedure.Actions.ShouldHaveSingleItem().Target.ShouldBe("dbo.CycleLog");
        (await Scalar<int>("SELECT COUNT(*) FROM dbo.Cycled")).ShouldBe(1);
        missing.IsFailure.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task APurgeDeletesOnlyOlderRowsAndAtMostTheStatedNumber()
    {
        await Start();
        await Exec(_database, "CREATE TABLE dbo.Log (Id int NOT NULL PRIMARY KEY, At datetimeoffset NULL, LocalAt datetime2 NOT NULL, Note varchar(10) NULL)");
        await Exec(_database, """
            INSERT INTO dbo.Log (Id, At, LocalAt) VALUES
                (1, '2026-06-01T00:00:00+00:00', '2026-06-01T00:00:00'),
                (2, '2026-06-02T00:00:00+00:00', '2026-06-02T00:00:00'),
                (3, '2026-07-01T13:30:00+02:00', '2026-07-01T06:59:00'),
                (4, '2026-07-01T12:00:00+00:00', '2026-07-01T07:00:00'),
                (5, NULL, '2026-07-01T08:00:00')
            """);
        var log = new MaintainedObject("dbo", "Log");
        PurgeRowsCommand Purge(int mostRows) => new(log, "At", Cutoff, null, mostRows, null);

        var first = await Run(Purge(2));
        var second = await Run(Purge(2));
        var third = await Run(Purge(2));

        first.Rows.ShouldBe(2);
        second.Rows.ShouldBe(1);
        third.Rows.ShouldBe(0);
        (await Scalar<string>("SELECT STRING_AGG(CONVERT(varchar(10), Id), ',') WITHIN GROUP (ORDER BY Id) FROM dbo.Log")).ShouldBe("4,5");

        // 12:00 UTC is 07:00 in Chicago in July, so only the row of 06:59 would be older; it is gone already, and 07:00 itself stays.
        (await Run(new PurgeRowsCommand(log, "LocalAt", Cutoff, "America/Chicago", 10, null))).Rows.ShouldBe(0);
        (await Run(new PurgeRowsCommand(log, "LocalAt", Cutoff.AddMinutes(1), "America/Chicago", 10, null))).Rows.ShouldBe(1);
    }

    [Theory]
    [InlineData("LocalAt", null, "requires the time zone")]
    [InlineData("At", "America/Chicago", "takes no time zone")]
    [InlineData("Note", null, "has no dates")]
    [InlineData("Missing", null, "has no column")]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task APurgeByAColumnItCannotCompareDeletesNothing(string column, string? zone, string reason)
    {
        await Start();
        await Exec(_database, "CREATE TABLE dbo.Log (At datetimeoffset NOT NULL, LocalAt datetime2 NOT NULL, Note varchar(10) NULL)");
        await Exec(_database, "INSERT INTO dbo.Log VALUES ('2020-01-01T00:00:00+00:00', '2020-01-01', '2020-01-01')");

        var result = await Connection().Execute(
            new PurgeRowsCommand(new MaintainedObject("dbo", "Log"), column, Cutoff, zone, 10, null), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.CurrentMessage.ShouldNotBeNull().ShouldContain(reason);
        (await Scalar<int>("SELECT COUNT(*) FROM dbo.Log")).ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ACommandStopsAtItsOwnTimeoutAndTheFailureSaysWhoSetIt()
    {
        await Start();
        await Exec(_database, "CREATE TABLE dbo.Log (At datetimeoffset NOT NULL)");
        await Exec(_database, "INSERT INTO dbo.Log VALUES ('2020-01-01T00:00:00+00:00')");
        await using var holder = new SqlConnection(ConnectionString(_database));
        await holder.OpenAsync(TestContext.Current.CancellationToken);
        await using var held = (SqlTransaction)await holder.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await using var hold = new SqlCommand("UPDATE dbo.Log SET At = At", holder, held);
        await hold.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);

        var result = await Connection().Execute(
            new PurgeRowsCommand(new MaintainedObject("dbo", "Log"), "At", Cutoff, null, 10, new MaintenanceTimeout(TimeSpan.FromSeconds(1), "step 'Nightly'")),
            TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Messages[0].Code.ShouldBe("MSSQL-81010");
        result.Messages[0].Message.ShouldContain("step 'Nightly'");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task APurgeOfTheRowsOfTwoTenantsInADeclaredStoreRunsOnlyForTheGlobalTenant()
    {
        await Start();
        var tenantA = Guid.CreateVersion7();
        var tenantB = Guid.CreateVersion7();
        await Exec(_database, "CREATE TABLE dbo.RunHistory (Id int NOT NULL PRIMARY KEY, TenantId uniqueidentifier NOT NULL, At datetimeoffset NOT NULL)");
        await Exec(_database, $"""
            INSERT INTO dbo.RunHistory (Id, TenantId, At) VALUES
                (1, '{tenantA}', '2026-06-01T00:00:00+00:00'),
                (2, '{tenantB}', '2026-06-02T00:00:00+00:00'),
                (3, '{tenantA}', '2026-07-02T00:00:00+00:00'),
                (4, '{tenantB}', '2026-07-02T00:00:00+00:00')
            """);

        // One row at a time, so the person and the run of the global tenant each have a row to delete.
        var purge = new PurgeRowsCommand(new MaintainedObject("dbo", "RunHistory"), "At", Cutoff, null, 1, null);
        var token = TestContext.Current.CancellationToken;

        var personOfA = await Gateway(Person(tenantA, isGlobal: false)).Execute(purge, DeclaredStore, token);
        var runOfA = await Gateway(TenantRun(tenantA)).Execute(purge, DeclaredStore, token);
        var kept = await RunHistoryIds();
        var globalPerson = await Gateway(Person(AuthConstants.GlobalTenantId, isGlobal: true)).Execute(purge, DeclaredStore, token);
        var globalRun = await Gateway(TenantRun(AuthConstants.GlobalTenantId)).Execute(purge, DeclaredStore, token);

        kept.ShouldBe("1,2,3,4");
        personOfA.IsFailure.ShouldBeTrue();
        runOfA.IsFailure.ShouldBeTrue();
        globalPerson.IsSuccess.ShouldBeTrue(globalPerson.CurrentMessage);
        globalRun.IsSuccess.ShouldBeTrue(globalRun.CurrentMessage);
        (await RunHistoryIds()).ShouldBe("3,4");
    }

    private Task<string> RunHistoryIds() =>
        Scalar<string>("SELECT STRING_AGG(CONVERT(varchar(10), Id), ',') WITHIN GROUP (ORDER BY Id) FROM dbo.RunHistory");

    // A data engineer signed in to a tenant, with the claims a token has.
    private static ClaimsPrincipalAuthenticationContext Person(Guid tenant, bool isGlobal)
    {
        List<Claim> claims = [new("sub", Guid.CreateVersion7().ToString()), new("tenantId", tenant.ToString()), new("roles", "DataEngineer")];
        if (isGlobal)
            claims.Add(new Claim("globalTenant", "true"));

        return new ClaimsPrincipalAuthenticationContext(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")));
    }

    // A scheduled run, which acts as no person.
    private static TenantRunAuthenticationContext TenantRun(Guid tenant) => new(Guid.CreateVersion7(), "Tidy", tenant, ["DataEngineer"], []);

    // The gateway a pipeline step uses, on a store the host declares whose connection is the scratch database.
    private EtlGatewayService Gateway(IAuthenticationContext caller)
    {
        var stores = new Mock<IDataStoreProvider>();
        stores.Setup(s => s.GetReference(DeclaredStore, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<DataStoreReference>.Success(new DataStoreReference(DeclaredStore, null, true)));
        var declared = new Mock<IDeclaredConnectionProvider>();
        declared.Setup(d => d.Get(DeclaredStore, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IDataConnection>.Success(Database()));
        var accessor = new Mock<IAuthenticationContextAccessor>();
        accessor.SetupGet(a => a.Current).Returns(caller);
        // A declared store has no stored row, which the real provider answers with a success that holds no value.
        var rows = new Mock<IDomainConfigurationProvider<IDataStoreImplementationConfiguration>>(MockBehavior.Strict);
        rows.Setup(r => r.Get(DeclaredStore, ConfigurationLevels.RecordOnly, It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IDataStoreImplementationConfiguration>.Success(default!));
        // Strict and without an answer: such a store has no stored connection to ask about.
        var purposes = new Mock<IConnectionPurposeGate>(MockBehavior.Strict);
        return new EtlGatewayService(
            rows.Object, Mock.Of<IDataConnectionProvider>(), Mock.Of<IPlatformConnectionProvider>(), declared.Object, stores.Object, purposes.Object, accessor.Object);
    }

    // Called first by every test, so a round without the server shows each one skipped.
    private async Task Start()
    {
        Assert.SkipUnless(!string.IsNullOrWhiteSpace(_server), $"{Variable} holds no SQL Server: the maintenance tests need a throwaway server.");
        await Exec("master", $"CREATE DATABASE [{_database}]");
        _started = true;
    }

    private string ConnectionString(string database) => new SqlConnectionStringBuilder(_server) { InitialCatalog = database, Pooling = false }.ConnectionString;

    private async Task<MaintenanceOutcome> Run(IMaintenanceCommand command)
    {
        var result = await Connection().Execute(command, TestContext.Current.CancellationToken);
        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        return result.Value.ShouldNotBeNull();
    }

    private MsSqlScriptConnection Connection() => new(Database());

    private MsSqlConnection Database()
    {
        var server = new SqlConnectionStringBuilder(_server);
        var address = server.DataSource.Split(',');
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
                Name = "Fdw10372",
                Server = address[0],
                Port = address.Length > 1 ? int.Parse(address[1], CultureInfo.InvariantCulture) : 1433,
                Database = _database,
                AuthenticationType = "SqlAuth",
                AdditionalProperties = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Username"] = server.UserID,
                    ["SecretKeyName"] = "Fdw10372",
                    ["SecretManagerName"] = "Fdw10372",
                },
                Encrypt = server.Encrypt != SqlConnectionEncryptOption.Optional,
                TrustServerCertificate = server.TrustServerCertificate,
                EnableConnectionPooling = false,
                MaxPoolSize = 100,
                DefaultSchema = "dbo",
                MaxSerialInsert = 1000,
                CommandTimeoutSeconds = 60,
                ConnectionTimeoutSeconds = 30,
            },
            resolvedSecret: server.Password);
        created.IsSuccess.ShouldBeTrue(created.CurrentMessage);
        return created.Value.ShouldBeOfType<MsSqlConnection>();
    }

    private async Task Exec(string database, string sql)
    {
        await using var connection = new SqlConnection(ConnectionString(database));
        await connection.OpenAsync(CancellationToken.None);
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }

    private async Task<T> Scalar<T>(string sql)
    {
        await using var connection = new SqlConnection(ConnectionString(_database));
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(sql, connection);
        return (await command.ExecuteScalarAsync(TestContext.Current.CancellationToken)).ShouldBeOfType<T>();
    }
}
