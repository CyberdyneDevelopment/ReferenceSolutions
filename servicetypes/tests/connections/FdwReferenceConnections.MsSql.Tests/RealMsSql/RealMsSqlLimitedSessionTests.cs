using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Data.MsSql;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Sql;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests.RealMsSql;

/// <summary>
/// A connection for general use keeps its sessions in its own database (FDW-10829). Each test has two databases and a login of its own on a real SQL Server,
/// dropped after it. Skipped unless <c>FDW_TEST_MSSQL_CONNECTION</c> holds a login that may create databases and logins.
/// </summary>
[Collection(nameof(RealMsSqlScratchCollection))]
public sealed class RealMsSqlLimitedSessionTests : IAsyncDisposable
{
    private const string OutsideRefused = "MSSQL-100829";

    private static readonly Guid Id = Guid.Parse("10829000-0000-0000-0000-000000000001");

    private readonly string? _server = Environment.GetEnvironmentVariable(RealMsSqlKeysFixture.ConnectionVariable);
    private readonly string _own = $"l10829o_{Guid.NewGuid():N}"[..20];
    private readonly string _other = $"l10829x_{Guid.NewGuid():N}"[..20];
    private readonly string _login = $"l10829_{Guid.NewGuid():N}"[..20];
    private readonly string _linked = $"l10829ls{Guid.NewGuid():N}"[..20];
    private readonly string _guest = $"l10829g_{Guid.NewGuid():N}"[..20];

    // Random, used once for this login, and never put in a log, message or commit.
    private readonly string _password = $"Aa1!{Guid.NewGuid():N}";
    private bool _started;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (!_started)
            return;

        SqlConnection.ClearAllPools();
        await Exec("master", $"IF EXISTS (SELECT 1 FROM sys.servers WHERE name = '{_linked}') EXEC sp_dropserver '{_linked}', 'droplogins'");
        foreach (var database in (string[])[_own, _other, _guest])
            await Exec("master", $"IF DB_ID('{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END");
        await Exec("master", $"IF SUSER_ID('{_login}') IS NOT NULL DROP LOGIN [{_login}]");
    }

    [Theory]
    [InlineData("Synonym")]
    [InlineData("View")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ARowOfAnotherDatabaseIsNotReadThroughWhatTheOwnDatabaseHolds(string through)
    {
        await Start(reachesOther: true);
        await Exec(_own, string.Equals(through, "Synonym", StringComparison.Ordinal)
            ? $"CREATE SYNONYM dbo.Outside FOR [{_other}].dbo.Item"
            : $"CREATE VIEW dbo.Outside AS SELECT * FROM [{_other}].dbo.Item");

        var own = await Read(Limited(), "Item");
        var outside = await Read(Limited(), "Outside");
        var unlimited = await Read(Connection(null), "Outside");

        own.ShouldBe(["own"]);
        outside.ShouldBe([OutsideRefused]);
        unlimited.ShouldBe(["other"]);
    }

    [Theory]
    [InlineData("SELECT Name FROM [{0}].dbo.Item")]
    [InlineData("EXEC [{0}].sys.sp_executesql N'SELECT Name FROM dbo.Item'")]
    [InlineData("USE [{0}]; SELECT Name FROM dbo.Item")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ATextThatLeavesTheDatabaseIsRefused(string text)
    {
        await Start(reachesOther: true);
        await using var session = await Open(Limited());

        session.IsLimited.ShouldBeTrue();
        var refused = await Should.ThrowAsync<SqlException>(() => Scalar(session.Connection, text.Replace("{0}", _other, StringComparison.Ordinal)));

        refused.Number.ShouldBeOneOf(916, 15274, 15562);
    }

    [Theory]
    [InlineData("BEGIN TRY REVERT END TRY BEGIN CATCH END CATCH; SELECT Name FROM [{0}].dbo.Item", 916)]
    [InlineData("DECLARE @cookie varbinary(8000) = 0x0000000000000000; BEGIN TRY REVERT WITH COOKIE = @cookie END TRY BEGIN CATCH END CATCH; SELECT Name FROM [{0}].dbo.Item", 916)]
    [InlineData("REVERT; SELECT Name FROM [{0}].dbo.Item", 15591)]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ARevertDoesNotLeaveTheDatabase(string text, int firstError)
    {
        await Start(reachesOther: true);
        await using var session = await Open(Limited());

        session.IsLimited.ShouldBeTrue();

        // The whole batch runs. A caught or cookie-guessed REVERT does not drop the session's own-database context, a plain REVERT is refused with 15591, and the SELECT after it is refused, so no row of the other database comes back. ExecuteScalar would read the first error only and never see such a row.
        var (rows, ended) = await Run(session.Connection, text.Replace("{0}", _other, StringComparison.Ordinal));

        rows.ShouldBeEmpty();
        ended.ShouldNotBeNull().Number.ShouldBe(firstError);
    }

    [Theory]
    [InlineData("INSERT INTO [{0}].dbo.Item VALUES ('x', 1, 0)")]
    [InlineData("UPDATE [{0}].dbo.Item SET Name = 'x'")]
    [InlineData("DELETE FROM [{0}].dbo.Item")]
    [InlineData("SELECT Name, IsCurrent, IsDeleted INTO [{0}].dbo.Copy FROM dbo.Item")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AWriteToAnotherDatabaseIsRefusedAndChangesNothing(string text)
    {
        await Start(reachesOther: true);

        // The login owns the other database, so only the session limit, not a missing permission, can refuse the write.
        await Exec(_other, $"ALTER ROLE db_owner ADD MEMBER [{_login}]");
        var statement = text.Replace("{0}", _other, StringComparison.Ordinal);

        // An unlimited connection makes the write, which proves the login may and that the limit, not a permission, refuses it next; then the other database is put back.
        await using (var free = await Open(Connection(null)))
            await NonQuery(free.Connection, statement);
        await ResetOther();

        await using var session = await Open(Limited());
        session.IsLimited.ShouldBeTrue();
        var refused = await Should.ThrowAsync<SqlException>(() => NonQuery(session.Connection, statement));

        refused.Number.ShouldBeOneOf(916, 15274, 15562);
        await OtherIsUnchanged();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task TheLimitedSessionWritesItsOwnDatabase()
    {
        await Start(reachesOther: true);

        // The limit keeps the session in its own database; it does not stop it working there.
        await Exec(_own, $"ALTER ROLE db_datawriter ADD MEMBER [{_login}]");
        await using var session = await Open(Limited());

        session.IsLimited.ShouldBeTrue();
        await NonQuery(session.Connection, "INSERT INTO dbo.Item VALUES ('more', 1, 0)");

        (await ScalarOf(_own, "SELECT COUNT(*) FROM dbo.Item")).ShouldBe(2);
    }

    [Theory]
    [InlineData("EXEC('SELECT Name FROM [{0}].dbo.Item')")]
    [InlineData("EXEC('INSERT INTO [{0}].dbo.Item VALUES (''x'', 1, 0)')")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ADynamicStatementCannotLeaveTheDatabase(string text)
    {
        await Start(reachesOther: true);
        await Exec(_other, $"ALTER ROLE db_owner ADD MEMBER [{_login}]");
        await using var session = await Open(Limited());

        session.IsLimited.ShouldBeTrue();

        // EXEC of a string runs in the session's own context, so the statement it builds is refused the same way and reads or writes nothing of the other database.
        var (rows, ended) = await Run(session.Connection, text.Replace("{0}", _other, StringComparison.Ordinal));

        rows.ShouldBeEmpty();
        ended.ShouldNotBeNull().Number.ShouldBeOneOf(916, 15274, 15562);
        await OtherIsUnchanged();
    }

    [Theory]
    [InlineData("SELECT Name FROM [{0}].dbo.Item")]
    [InlineData("INSERT INTO [{0}].dbo.Item VALUES ('x', 1, 0)")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AProcedureOfTheOwnDatabaseCannotReachAnother(string body)
    {
        await Start(reachesOther: true);
        await Exec(_other, $"ALTER ROLE db_owner ADD MEMBER [{_login}]");

        // A procedure the own database holds, run by anyone. Cross-database ownership chaining is off, so its body runs in the caller's own-database context and the reach is refused.
        await Exec(_own, $"CREATE PROCEDURE dbo.ReachOut AS BEGIN {body.Replace("{0}", _other, StringComparison.Ordinal)} END");
        await Exec(_own, "GRANT EXECUTE ON dbo.ReachOut TO public");
        await using var session = await Open(Limited());

        session.IsLimited.ShouldBeTrue();
        var (rows, ended) = await Run(session.Connection, "EXEC dbo.ReachOut");

        rows.ShouldBeEmpty();
        ended.ShouldNotBeNull().Number.ShouldBeOneOf(916, 15274, 15562);
        await OtherIsUnchanged();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ATriggerOfTheOwnDatabaseCannotReachAnother()
    {
        await Start(reachesOther: true);
        await Exec(_other, $"ALTER ROLE db_owner ADD MEMBER [{_login}]");
        await Exec(_own, "GRANT INSERT ON dbo.Item TO public");

        // A trigger the own database holds that writes the other one. Its reach is refused, so the insert that fires it is rolled back and neither database changes.
        await Exec(_own, $"CREATE TRIGGER dbo.OutOnInsert ON dbo.Item AFTER INSERT AS BEGIN INSERT INTO [{_other}].dbo.Item SELECT Name, IsCurrent, IsDeleted FROM inserted; END");
        await using var session = await Open(Limited());

        session.IsLimited.ShouldBeTrue();
        var refused = await Should.ThrowAsync<SqlException>(() => NonQuery(session.Connection, "INSERT INTO dbo.Item VALUES ('fire', 1, 0)"));

        refused.Number.ShouldBeOneOf(916, 15274, 15562);
        (await ScalarOf(_own, "SELECT COUNT(*) FROM dbo.Item")).ShouldBe(1);
        await OtherIsUnchanged();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AnAdHocDistributedQueryCannotLeaveTheDatabase()
    {
        await Start(reachesOther: true);
        await Exec(_other, $"ALTER ROLE db_owner ADD MEMBER [{_login}]");
        await using var session = await Open(Limited());

        session.IsLimited.ShouldBeTrue();

        // OPENROWSET opens a remote connection. The session's own-database context is not trusted for a remote server, so the limit refuses it (15274) before the server reaches the Ad Hoc Distributed Queries setting. A server with that setting on is not covered here.
        var (rows, ended) = await Run(session.Connection, $"SELECT Name FROM OPENROWSET('MSOLEDBSQL', 'Server={new SqlConnectionStringBuilder(_server).DataSource};Database={_other};UID={_login};PWD={_password}', 'SELECT Name FROM dbo.Item')");

        rows.ShouldBeEmpty();
        ended.ShouldNotBeNull().Number.ShouldBe(15274);
    }

    [Theory]
    [InlineData("SELECT Name FROM [{0}].[{1}].dbo.Item")]
    [InlineData("INSERT INTO [{0}].[{1}].dbo.Item VALUES ('x', 1, 0)")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ALinkedServerCannotLeaveTheDatabase(string text)
    {
        await Start(reachesOther: true);
        await Exec(_other, $"ALTER ROLE db_owner ADD MEMBER [{_login}]");

        // A linked server that points back to this same server, reached by the login's own credentials. The provider string carries User ID so a non-sysadmin login has a SQL login to present (the mapping keeps the password), and TrustServerCertificate for the loopback's self-signed certificate. DisposeAsync drops it even when the test fails.
        await Exec("master", $"EXEC sp_addlinkedserver @server = '{_linked}', @srvproduct = '', @provider = 'MSOLEDBSQL', @datasrc = @@SERVERNAME, @provstr = N'Encrypt=Optional;TrustServerCertificate=yes;User ID={_login}'");
        await Exec("master", $"EXEC sp_addlinkedsrvlogin @rmtsrvname = '{_linked}', @useself = 'false', @locallogin = NULL, @rmtuser = '{_login}', @rmtpassword = '{_password}'");
        var statement = text.Replace("{0}", _linked, StringComparison.Ordinal).Replace("{1}", _other, StringComparison.Ordinal);

        // The unlimited session reaches the other database through the linked server; the limited one must not, read or write.
        await using (var free = await Open(Connection(null)))
            (await Run(free.Connection, statement)).Ended.ShouldBeNull();
        await Exec(_other, "DELETE FROM dbo.Item WHERE Name = 'x'");

        await using var session = await Open(Limited());
        session.IsLimited.ShouldBeTrue();

        // A four-part query runs the remote read or write under the session's own context, which SQL Server does not trust for a linked server, so it is refused (15274) and the other database is untouched.
        var (rows, ended) = await Run(session.Connection, statement);

        rows.ShouldBeEmpty();
        ended.ShouldNotBeNull().Number.ShouldBe(15274);
        (await ScalarOf(_other, "SELECT COUNT(*) FROM dbo.Item")).ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AGuestDatabaseRefusesTheLimitedSession()
    {
        await Start(reachesOther: true);

        // A user database the login reaches only through guest, with no user of its own there. EXECUTE AS USER does not close it, so the session is refused at the open instead.
        await Exec("master", $"CREATE DATABASE [{_guest}]");
        await Exec(_guest, "CREATE TABLE dbo.Item (Name varchar(20) NOT NULL, IsCurrent bit NOT NULL, IsDeleted bit NOT NULL)");
        await Exec(_guest, "INSERT INTO dbo.Item VALUES ('guest', 1, 0)");
        await Exec(_guest, "GRANT CONNECT TO guest; GRANT SELECT, INSERT ON dbo.Item TO guest");
        var connection = Limited();

        // The unlimited session reaches the guest database for a read and a write, which proves the reach is real; then it is put back.
        await using (var free = await Open(Connection(null)))
        {
            (await Run(free.Connection, $"SELECT Name FROM [{_guest}].dbo.Item")).Rows.ShouldBe(["guest"]);
            await NonQuery(free.Connection, $"INSERT INTO [{_guest}].dbo.Item VALUES ('x', 1, 0)");
        }
        await Exec(_guest, "DELETE FROM dbo.Item WHERE Name = 'x'");

        // The limited session is refused at the open, so neither a read nor a write of the guest database happens and it is unchanged.
        var refused = await connection.OpenSession(Token);
        refused.IsFailure.ShouldBeTrue();
        refused.Messages[0].Code.ShouldBe("MSSQL-100839");
        (await ScalarOf(_guest, "SELECT COUNT(*) FROM dbo.Item")).ShouldBe(1);

        // With guest shut out, the same connection opens, limited, and reads its own database.
        await Exec(_guest, "REVOKE CONNECT FROM guest");
        await using var session = await Open(connection);
        session.IsLimited.ShouldBeTrue();
        (await Scalar(session.Connection, "SELECT Name FROM dbo.Item")).ShouldBe("own");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AGuestDatabaseLimitsAndRefusesALoginThatReachesItsOwnAlone()
    {
        await Start(reachesOther: false);

        // The login has a user in its own database alone; a user database open to guest makes it reach out, so it is limited and then refused, not let through as reaching only its own.
        await Exec("master", $"CREATE DATABASE [{_guest}]");
        await Exec(_guest, "GRANT CONNECT TO guest");

        var refused = await Limited().OpenSession(Token);

        refused.IsFailure.ShouldBeTrue();
        refused.Messages[0].Code.ShouldBe("MSSQL-100839");
    }

    [Theory]
    [InlineData("master")]
    [InlineData("tempdb")]
    [InlineData("msdb")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ASystemDatabaseStaysOpenToTheLimitedSession(string system)
    {
        await Start(reachesOther: true);
        await using var session = await Open(Limited());

        session.IsLimited.ShouldBeTrue();

        // master, tempdb and msdb stay open to every login through guest; the limit covers user databases, and the check leaves out system databases (id 1-4). This shows SQL Server's own behaviour, so the changelog tells operators to keep no data, and no global temporary table, there.
        var (rows, ended) = await Run(session.Connection, $"SELECT TOP 1 name FROM [{system}].sys.objects ORDER BY name");

        ended.ShouldBeNull();
        rows.ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ALoginThatCannotListTheDatabasesIsRefused(bool reachesOther)
    {
        await Start(reachesOther);

        // DENY VIEW ANY DATABASE leaves the login unable to list the server's databases, so a database open to guest cannot be ruled out. That alone makes it reach out, so even a login that reaches only its own is refused here.
        await Exec("master", $"DENY VIEW ANY DATABASE TO [{_login}]");
        var connection = Limited();

        var refused = await connection.OpenSession(Token);
        refused.IsFailure.ShouldBeTrue();
        refused.Messages[0].Code.ShouldBe("MSSQL-100840");

        // With the deny taken back the login lists the databases again, so the same connection opens; reaching another database it is limited.
        await Exec("master", $"REVOKE VIEW ANY DATABASE FROM [{_login}]");
        await using var session = await Open(connection);
        if (reachesOther)
            session.IsLimited.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ALoginThatReachesItsOwnDatabaseAloneIsNotLimited()
    {
        await Start(reachesOther: false);

        await using var session = await Open(Limited());

        // Another database of the server that every login may open (guest), or a linked server, is a reach of the server and not of this login.
        if (await ScalarOf("master", "SELECT CAST(CASE WHEN EXISTS (SELECT 1 FROM sys.servers WHERE is_linked = 1 AND is_data_access_enabled = 1) THEN 1 ELSE 0 END AS int)") is 1)
            Assert.Skip("The server has a linked server, which every login reaches.");

        session.IsLimited.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ASessionGoesBackToItsPoolAndIsUsedAgain()
    {
        await Start(reachesOther: true);
        var connection = Limited();
        object? first;
        await using (var session = await Open(connection))
        {
            first = await Scalar(session.Connection, "SELECT @@SPID");
        }

        await using var again = await Open(connection);

        again.IsLimited.ShouldBeTrue();
        (await Scalar(again.Connection, "SELECT @@SPID")).ShouldBe(first);
        (await Scalar(again.Connection, "SELECT Name FROM dbo.Item")).ShouldBe("own");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AUnitOfWorkGivesItsSessionBack()
    {
        await Start(reachesOther: true);
        var connection = Limited();

        for (var round = 0; round < 2; round++)
        {
            var begun = await connection.BeginTransaction(Token);
            begun.IsSuccess.ShouldBeTrue(begun.CurrentMessage);
            await using var unit = begun.Value.ShouldNotBeNull();
            (await unit.Commit(Token)).IsSuccess.ShouldBeTrue();
        }

        (await Read(connection, "Item")).ShouldBe(["own"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AListedConnectionIsLimitedOnlyWhenItReachesThePlatform(bool reachesPlatform)
    {
        await Start(reachesOther: true);
        var platform = new MsSqlConnectionConfiguration { Name = "Platform", Database = reachesPlatform ? _other : "NoDatabaseOfThisServer" };
        var connection = Connection(new MsSqlSessionLimits(TimeSpan.FromMinutes(5), [Id], TimeProvider.System));
        Keep(connection, platform);

        await using var session = await Open(connection);

        session.IsLimited.ShouldBe(reachesPlatform);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ATrustworthyDatabaseIsRefusedForALoginThatReachesAnother()
    {
        await Start(reachesOther: true);
        await Exec("master", $"ALTER DATABASE [{_own}] SET TRUSTWORTHY ON");
        var connection = Limited();

        var refused = await connection.OpenSession(Token);
        await Exec("master", $"ALTER DATABASE [{_own}] SET TRUSTWORTHY OFF");
        await using var opened = await Open(connection);

        refused.IsFailure.ShouldBeTrue();
        refused.Messages[0].Code.ShouldBe("MSSQL-100830");
        opened.IsLimited.ShouldBeTrue();
    }

    private static async Task<MsSqlSession> Open(MsSqlConnection connection)
    {
        var opened = await connection.OpenSession(Token);
        opened.IsSuccess.ShouldBeTrue(opened.CurrentMessage);
        return opened.Value.ShouldNotBeNull();
    }

    // The names of the rows, or the code of the refusal.
    private static async Task<List<string?>> Read(MsSqlConnection connection, string table)
    {
        var read = await connection.QueryConfigurationTable("dbo", table, Token);
        return read.IsFailure ? [read.Messages[0].Code] : [.. read.Value.ShouldNotBeNull().Select(row => row["Name"] as string)];
    }

    private MsSqlConnection Limited()
    {
        var connection = Connection(new MsSqlSessionLimits(TimeSpan.FromMinutes(5), [], TimeProvider.System));
        Keep(connection);
        return connection;
    }

    private static void Keep(MsSqlConnection connection, params IConnectionImplementationConfiguration[] platform)
        => connection.KeepSessionsInOwnDatabase(_ => Task.FromResult<IGenericResult<IReadOnlyList<IConnectionImplementationConfiguration>>>(
            GenericResult<IReadOnlyList<IConnectionImplementationConfiguration>>.Success(platform)));

    // One physical connection, so a second session is the first one used again.
    private MsSqlConnection Connection(MsSqlSessionLimits? limits)
        => new(
            NullLogger<MsSqlConnection>.Instance,
            new MsSqlConnectionConfiguration { Id = Id, Name = "Warehouse", Database = _own, MaxSerialInsert = 1000 },
            new SqlConnectionStringBuilder(_server) { InitialCatalog = _own, IntegratedSecurity = false, UserID = _login, Password = _password, Pooling = true, MaxPoolSize = 1 }.ConnectionString,
            commandTimeoutSeconds: 30)
        {
            TranslationSettings = new TranslationSettings(50),
            ProbeTimeoutSeconds = 5,
            SessionContextApplyTimeoutSeconds = 5,
            BulkCopySettings = new MsSqlBulkCopySettings(1000, 300, TableLock: false),
            SessionLimits = limits,
        };

    // Called first by every test, so a round without the server shows each one skipped.
    private async Task Start(bool reachesOther)
    {
        Assert.SkipUnless(!string.IsNullOrWhiteSpace(_server), $"{RealMsSqlKeysFixture.ConnectionVariable} holds no SQL Server: the limited session tests need one.");
        _started = true;
        await Exec("master", $"CREATE LOGIN [{_login}] WITH PASSWORD = '{_password}', CHECK_POLICY = OFF");
        foreach (var (database, name) in ((string, string)[])[(_own, "own"), (_other, "other")])
        {
            await Exec("master", $"CREATE DATABASE [{database}]");
            await Exec(database, "CREATE TABLE dbo.Item (Name varchar(20) NOT NULL, IsCurrent bit NOT NULL, IsDeleted bit NOT NULL)");
            await Exec(database, $"INSERT INTO dbo.Item VALUES ('{name}', 1, 0)");
            if (reachesOther || string.Equals(database, _own, StringComparison.Ordinal))
                await Exec(database, $"CREATE USER [{_login}] FOR LOGIN [{_login}]; ALTER ROLE db_datareader ADD MEMBER [{_login}]");
        }
    }

    private async Task Exec(string database, string sql)
    {
        await using var connection = new SqlConnection(new SqlConnectionStringBuilder(_server) { InitialCatalog = database, Pooling = false }.ConnectionString);
        await connection.OpenAsync(CancellationToken.None);
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }

    private async Task<object?> ScalarOf(string database, string sql)
    {
        await using var connection = new SqlConnection(new SqlConnectionStringBuilder(_server) { InitialCatalog = database, Pooling = false }.ConnectionString);
        await connection.OpenAsync(Token);
        return await Scalar(connection, sql);
    }

    private static async Task<object?> Scalar(SqlConnection connection, string sql)
    {
        await using var command = new SqlCommand(sql, connection);
        return await command.ExecuteScalarAsync(Token);
    }

    // Runs the whole batch, collecting every row of every result set and the first SqlException that ends it.
    private static async Task<(List<string?> Rows, SqlException? Ended)> Run(SqlConnection connection, string sql)
    {
        var rows = new List<string?>();
        await using var command = new SqlCommand(sql, connection);
        try
        {
            await using var reader = await command.ExecuteReaderAsync(Token);
            do
            {
                while (await reader.ReadAsync(Token))
                    rows.Add(reader[0] as string);
            }
            while (await reader.NextResultAsync(Token));
        }
        catch (SqlException ended)
        {
            return (rows, ended);
        }

        return (rows, null);
    }

    private static async Task NonQuery(SqlConnection connection, string sql)
    {
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Token);
    }

    // The other database still holds its one 'other' row, with nothing added, changed or removed.
    private async Task OtherIsUnchanged()
    {
        (await ScalarOf(_other, "SELECT COUNT(*) FROM dbo.Item")).ShouldBe(1);
        (await ScalarOf(_other, "SELECT Name FROM dbo.Item")).ShouldBe("other");
        (await ScalarOf(_other, "SELECT COUNT(*) FROM sys.tables WHERE name = 'Copy'")).ShouldBe(0);
    }

    // Puts the other database back to its one 'other' row with no leftover table, between an unlimited write and the limited one.
    private Task ResetOther()
        => Exec(_other, "IF OBJECT_ID('dbo.Copy') IS NOT NULL DROP TABLE dbo.Copy; TRUNCATE TABLE dbo.Item; INSERT INTO dbo.Item VALUES ('other', 1, 0);");
}
