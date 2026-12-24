using System;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.Connections.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Sqlite.Tests;

/// <summary>
/// The command timeout a SQLite connection gives its commands and scripts (FDW-3279, FDW-3284). Microsoft.Data.Sqlite gives a command the
/// default timeout of the connection string it is attached to, so the resolved number has to be in that string whatever it is, 30
/// included, and not left to the driver's own default. The number is the connection's own, else the default its connection type declares,
/// which a host changes at registration (FDW-4904).
/// </summary>
public sealed class SqliteConnectionStringTests
{
    private static SqliteConnectionConfiguration Configuration(int? defaultTimeout)
        => new() { Name = "Work", DataSource = "work.db", DefaultTimeout = defaultTimeout };

    private static SqliteConnectionFactory Factory(int? declaredTimeout)
        => new(
            NullLogger<SqliteConnectionFactory>.Instance,
            NullLogger<SqliteConnection>.Instance,
            new Mock<ISecretManagerProvider>().Object)
        {
            DefaultMaxParametersBeforeTempTable = 50,
            DefaultCommandTimeoutSeconds = declaredTimeout,
        };

    private static int TimeoutOf(IGenericConnection created)
    {
        using var ado = created.ShouldBeOfType<SqliteConnection>().CreateAdoConnection();
        return new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(ado.ConnectionString).DefaultTimeout;
    }

    [Theory]
    [InlineData(5)]
    [InlineData(30)]
    [InlineData(120)]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void TheResolvedTimeoutIsInTheConnectionStringWhateverItIs(int seconds)
    {
        var connectionString = SqliteConnectionFactory.BuildConnectionString(Configuration(seconds), seconds, password: null);

        new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString).DefaultTimeout.ShouldBe(seconds);
        connectionString.ShouldContain($"Default Timeout={seconds}");
    }

    [Theory]
    [InlineData("work.db;Mode=ReadOnly")]
    [InlineData("work.db;Password=other")]
    [InlineData("work\"db'file=name")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ADataSourceAndAKeyThatCarryASecondSettingParseBackAsExactlyTheirValues(string value)
    {
        var configuration = new SqliteConnectionConfiguration { Name = "Work", DataSource = value, DefaultTimeout = 30 };

        var built = SqliteConnectionFactory.BuildConnectionString(configuration, 30, value + "key");
        var parsed = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(built);

        parsed.DataSource.ShouldBe(value);
        parsed.Password.ShouldBe(value + "key");
        parsed.Mode.ShouldBe(Microsoft.Data.Sqlite.SqliteOpenMode.ReadWriteCreate);
        parsed.DefaultTimeout.ShouldBe(30);
        new System.Data.Common.DbConnectionStringBuilder { ConnectionString = built }.Count.ShouldBe(3);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ACommandOnAConnectionTakesTheConnectionStringsTimeout()
    {
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection(SqliteConnectionFactory.BuildConnectionString(Configuration(17), 17, password: null));
        using var command = new Microsoft.Data.Sqlite.SqliteCommand("SELECT 1");

        command.Connection = connection;

        command.CommandTimeout.ShouldBe(17);
    }

    [Theory]
    [InlineData(1000, 1)]
    [InlineData(1500, 2)]
    [InlineData(2000, 2)]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ACommandGivenItsOwnTimeoutTakesItInWholeSecondsRoundedUp(int milliseconds, int seconds)
    {
        using var command = new Microsoft.Data.Sqlite.SqliteCommand("SELECT 1");

        SqliteConnection.Limit(command, TimeSpan.FromMilliseconds(milliseconds));

        command.CommandTimeout.ShouldBe(seconds);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void TheTypeDeclaresItsTimeoutDefault()
        => new SqliteConnectionType().DeclaredDefaults[nameof(SqliteConnectionConfiguration.DefaultTimeout)].ShouldBe(30);

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AValueTheConnectionStatesWinsOverTheTypesDefault()
    {
        var created = Factory(60).Create(Configuration(45), resolvedSecret: null);

        created.IsSuccess.ShouldBeTrue();
        TimeoutOf(created.Value!).ShouldBe(45);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AConnectionThatStatesNoTimeoutTakesTheTypesDefault()
    {
        var created = Factory(60).Create(Configuration(null), resolvedSecret: null);

        created.IsSuccess.ShouldBeTrue();
        TimeoutOf(created.Value!).ShouldBe(60);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AConnectionThatStatesNoTimeoutFromAFactoryBuiltWithoutItsTypeIsNotBuiltAndTheFailureNamesIt()
    {
        var created = Factory(null).Create(Configuration(null), resolvedSecret: null);

        created.IsFailure.ShouldBeTrue();
        created.Messages[^1].Code.ShouldBe("ABSTRACTIONS3-61028");
        created.Messages[^1].Message.ShouldContain(nameof(SqliteConnectionConfiguration.DefaultTimeout));
    }
}
