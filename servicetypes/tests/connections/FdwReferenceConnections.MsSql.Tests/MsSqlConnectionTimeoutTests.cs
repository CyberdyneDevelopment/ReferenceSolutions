using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.Settings;
using Fdw.ServiceTypes;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>
/// The command, connect, probe and session context timeouts of a SQL Server connection come from the connection, else from the defaults its
/// connection type declares, which a host changes at registration; no number is written in code, and a create that leaves one out stores
/// nothing, so a later registration override reaches the connection (FDW-4904).
/// </summary>
[Collection(nameof(MsSqlTestCollection))]
public sealed class MsSqlConnectionTimeoutTests
{
    private static MsSqlConnectionConfiguration Configuration(int? commandTimeoutSeconds, int? connectionTimeoutSeconds = null)
        => new()
        {
            Name = "Warehouse",
            MaxSerialInsert = 1000,
            CommandTimeoutSeconds = commandTimeoutSeconds,
            ConnectionTimeoutSeconds = connectionTimeoutSeconds,
            Server = "localhost",
            Database = "TestDb",
            AuthenticationType = "WindowsAuth"
        };

    private static MsSqlConnectionFactory Factory(int? commandDefault, int? connectDefault, int? probeDefault = 5, int? applyDefault = 5)
        => new(
            NullLogger<MsSqlConnectionFactory>.Instance,
            NullLogger<MsSqlConnection>.Instance,
            new Mock<ISecretManagerProvider>().Object,
            authenticationContextAccessor: null)
        {
            DefaultMaxParametersBeforeTempTable = 50,
            DefaultCommandTimeoutSeconds = commandDefault,
            DefaultConnectionTimeoutSeconds = connectDefault,
            DefaultProbeTimeoutSeconds = probeDefault,
            DefaultSessionContextApplyTimeoutSeconds = applyDefault,
            DefaultBulkCopyBatchSize = 1000, DefaultBulkCopyTimeoutSeconds = 300, DefaultBulkCopyTableLock = false,
        };

    private static int CommandTimeoutOf(MsSqlConnection connection)
    {
        using var command = new SqlCommand("SELECT 1");
        using var sqlConnection = new SqlConnection();
        connection.Attach(command, sqlConnection);
        return command.CommandTimeout;
    }

    // The connection string the connection opens with carries both timeouts, so every command on it takes the command timeout (FDW-4904).
    private static SqlConnectionStringBuilder ConnectionStringOf(MsSqlConnection connection)
    {
        using var pooled = connection.CreatePooledConnection();
        return new SqlConnectionStringBuilder(pooled.ConnectionString);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void TheTypeDeclaresItsTimeoutDefaults()
    {
        var declared = new MsSqlConnectionType().DeclaredDefaults;

        declared[nameof(MsSqlConnectionConfiguration.CommandTimeoutSeconds)].ShouldBe(30);
        declared[nameof(MsSqlConnectionConfiguration.ConnectionTimeoutSeconds)].ShouldBe(15);
        declared[nameof(MsSqlConnectionConfiguration.ProbeTimeoutSeconds)].ShouldBe(5);
        declared[nameof(MsSqlConnectionConfiguration.SessionContextApplyTimeoutSeconds)].ShouldBe(5);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ARegistrationOverrideWinsOverTheDeclaredDefault()
    {
        var type = new MsSqlConnectionType();
        var field = nameof(MsSqlConnectionConfiguration.ConnectionTimeoutSeconds);
        try
        {
            ServiceTypeDefaults.Override(type, field, 120);

            DeclaredSeconds.Resolve(type, field, null).Value.ShouldBe(120);
        }
        finally
        {
            // Overrides are held for the process; put back the value the type declares so no other test reads this one.
            ServiceTypeDefaults.Override(type, field, type.DeclaredDefaults[field]);
        }
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AConnectionThatStatesNoTimeoutsTakesTheTypesDefaults()
    {
        var created = Factory(60, 20).Create(Configuration(null), resolvedSecret: null);

        created.IsSuccess.ShouldBeTrue();
        var connection = created.Value.ShouldBeOfType<MsSqlConnection>();
        CommandTimeoutOf(connection).ShouldBe(60);
        var builder = ConnectionStringOf(connection);
        builder.CommandTimeout.ShouldBe(60);
        builder.ConnectTimeout.ShouldBe(20);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AValueTheConnectionStatesWinsOverTheTypesDefault()
    {
        var created = Factory(60, 20).Create(Configuration(45, 9), resolvedSecret: null);

        created.IsSuccess.ShouldBeTrue();
        var connection = created.Value.ShouldBeOfType<MsSqlConnection>();
        CommandTimeoutOf(connection).ShouldBe(45);
        var builder = ConnectionStringOf(connection);
        builder.CommandTimeout.ShouldBe(45);
        builder.ConnectTimeout.ShouldBe(9);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AConnectionThatStatesNoTimeoutFromAFactoryBuiltWithoutItsTypeIsNotBuilt()
    {
        var created = Factory(null, 15).Create(Configuration(null), resolvedSecret: null);

        created.IsFailure.ShouldBeTrue();
        created.Messages[^1].Code.ShouldBe("ABSTRACTIONS3-61028");
        created.Messages[^1].Message.ShouldContain(nameof(MsSqlConnectionConfiguration.CommandTimeoutSeconds));
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AConnectionThatStatesATimeoutBelowOneSecondIsNotBuilt()
    {
        var created = Factory(30, 15).Create(Configuration(0), resolvedSecret: null);

        created.IsFailure.ShouldBeTrue();
        created.Messages[^1].Code.ShouldBe("ABSTRACTIONS3-61031");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void TheProbeAndSessionContextBatchTakeTheirOwnBoundsAndNotTheCommandTimeout()
    {
        var created = Factory(3600, 15).Create(Configuration(null), resolvedSecret: null);

        var connection = created.Value.ShouldBeOfType<MsSqlConnection>();
        connection.ProbeTimeoutSeconds.ShouldBe(5);
        connection.SessionContextApplyTimeoutSeconds.ShouldBe(5);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AProbeAndSessionContextTimeoutTheConnectionStatesWinOverTheTypesDefaults()
    {
        var configuration = Configuration(null);
        configuration.ProbeTimeoutSeconds = 2;
        configuration.SessionContextApplyTimeoutSeconds = 3;

        var connection = Factory(30, 15).Create(configuration, resolvedSecret: null).Value.ShouldBeOfType<MsSqlConnection>();

        connection.ProbeTimeoutSeconds.ShouldBe(2);
        connection.SessionContextApplyTimeoutSeconds.ShouldBe(3);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ACreateThatStatesNoTimeoutsStoresNoneAndALaterRegistrationOverrideReachesTheConnection()
    {
        var type = new MsSqlConnectionType();
        var body = new JsonObject
        {
            ["name"] = "Warehouse",
            ["server"] = "localhost",
            ["database"] = "TestDb",
            ["authenticationType"] = "WindowsAuth",
            ["maxSerialInsert"] = 1000,
            ["trustServerCertificate"] = false,
        };

        // The create path: what the type carries is filled in, except the timeouts, which are resolved where the connection is built.
        var filled = await ConfigurationCreateDefaults.Fill(
            body, typeof(MsSqlConnectionConfiguration), type, property => ConfigurationCreateDefaults.IsStated(body, property),
            new Lazy<IEffectiveSettingsProvider>(() => new Mock<IEffectiveSettingsProvider>(MockBehavior.Strict).Object), tenantId: null, "connection", "Warehouse",
            NullLogger.Instance, TestContext.Current.CancellationToken);

        filled.IsSuccess.ShouldBeTrue();
        foreach (var timeout in new[]
                 {
                     nameof(MsSqlConnectionConfiguration.CommandTimeoutSeconds), nameof(MsSqlConnectionConfiguration.ConnectionTimeoutSeconds),
                     nameof(MsSqlConnectionConfiguration.ProbeTimeoutSeconds), nameof(MsSqlConnectionConfiguration.SessionContextApplyTimeoutSeconds),
                 })
        {
            ConfigurationCreateDefaults.IsStated(filled.Value!, timeout).ShouldBeFalse(timeout);
        }

        ConfigurationCreateDefaults.IsStated(filled.Value!, nameof(MsSqlConnectionConfiguration.Port)).ShouldBeTrue();
        var stored = filled.Value!.Deserialize<MsSqlConnectionConfiguration>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        stored.CommandTimeoutSeconds.ShouldBeNull();

        // A host changes the default at registration after the connection was created; the next Register resolves it, and the stored
        // connection takes it.
        var field = nameof(MsSqlConnectionConfiguration.CommandTimeoutSeconds);
        try
        {
            ServiceTypeDefaults.Override(type, field, 77);

            var registered = DeclaredSeconds.Resolve(type, field, null).Value;
            var connection = Factory(registered, 15).Create(stored, resolvedSecret: null).Value.ShouldBeOfType<MsSqlConnection>();

            CommandTimeoutOf(connection).ShouldBe(77);
            ConnectionStringOf(connection).CommandTimeout.ShouldBe(77);
        }
        finally
        {
            // Overrides are held for the process; put back the value the type declares so no other test reads this one.
            ServiceTypeDefaults.Override(type, field, type.DeclaredDefaults[field]);
        }
    }
}
