using Fdw.Data.MsSql;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.ServiceTypes;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>
/// A SQL Server connection's bulk copy batch size, timeout and table lock come from the connection, else from the defaults its connection type
/// declares, which a host changes at registration; none is a literal in code (FDW-4959).
/// </summary>
[Collection(nameof(MsSqlTestCollection))]
public sealed class MsSqlConnectionBulkCopySettingsTests
{
    private static MsSqlConnectionConfiguration Configuration(int? batchSize = null, int? timeoutSeconds = null, bool? tableLock = null)
        => new()
        {
            Name = "Warehouse",
            MaxSerialInsert = 1000,
            Server = "localhost",
            Database = "TestDb",
            AuthenticationType = "WindowsAuth",
            BulkCopyBatchSize = batchSize,
            BulkCopyTimeoutSeconds = timeoutSeconds,
            BulkCopyTableLock = tableLock,
        };

    private static MsSqlConnectionFactory Factory(int? batchDefault = 1000, int? timeoutDefault = 300, bool? tableLockDefault = false)
        => new(
            NullLogger<MsSqlConnectionFactory>.Instance,
            NullLogger<MsSqlConnection>.Instance,
            new Mock<ISecretManagerProvider>().Object,
            authenticationContextAccessor: null)
        {
            DefaultMaxParametersBeforeTempTable = 50,
            DefaultCommandTimeoutSeconds = 30,
            DefaultConnectionTimeoutSeconds = 15,
            DefaultProbeTimeoutSeconds = 5,
            DefaultSessionContextApplyTimeoutSeconds = 5,
            DefaultBulkCopyBatchSize = batchDefault,
            DefaultBulkCopyTimeoutSeconds = timeoutDefault,
            DefaultBulkCopyTableLock = tableLockDefault,
        };

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Configuration")]
    public void TheTypeDeclaresItsBulkCopyDefaults()
    {
        var declared = new MsSqlConnectionType().DeclaredDefaults;

        declared[nameof(MsSqlConnectionConfiguration.BulkCopyBatchSize)].ShouldBe(1000);
        declared[nameof(MsSqlConnectionConfiguration.BulkCopyTimeoutSeconds)].ShouldBe(300);
        declared[nameof(MsSqlConnectionConfiguration.BulkCopyTableLock)].ShouldBe(false);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Configuration")]
    public void ARegistrationOverrideWinsOverTheDeclaredBulkCopyDefaults()
    {
        var type = new MsSqlConnectionType();
        var batch = nameof(MsSqlConnectionConfiguration.BulkCopyBatchSize);
        var tableLock = nameof(MsSqlConnectionConfiguration.BulkCopyTableLock);
        try
        {
            ServiceTypeDefaults.Override(type, batch, 5000);
            ServiceTypeDefaults.Override(type, tableLock, true);

            DeclaredSetting.Count(type, batch, null).Value.ShouldBe(5000);
            DeclaredSetting.Flag(type, tableLock, null).Value.ShouldBeTrue();
        }
        finally
        {
            // Overrides are held for the process; put back what the type declares so no other test reads these.
            ServiceTypeDefaults.Override(type, batch, type.DeclaredDefaults[batch]);
            ServiceTypeDefaults.Override(type, tableLock, type.DeclaredDefaults[tableLock]);
        }
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Configuration")]
    public void AConnectionThatStatesNoBulkCopySettingsTakesTheTypesDefaults()
    {
        var created = Factory(2000, 600, true).Create(Configuration(), resolvedSecret: null);

        created.IsSuccess.ShouldBeTrue(created.CurrentMessage);
        created.Value.ShouldBeOfType<MsSqlConnection>().BulkCopySettings.ShouldBe(new MsSqlBulkCopySettings(2000, 600, TableLock: true));
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Configuration")]
    public void BulkCopySettingsTheConnectionStatesWinOverTheTypesDefaults()
    {
        var created = Factory().Create(Configuration(250, 90, tableLock: true), resolvedSecret: null);

        created.IsSuccess.ShouldBeTrue(created.CurrentMessage);
        created.Value.ShouldBeOfType<MsSqlConnection>().BulkCopySettings.ShouldBe(new MsSqlBulkCopySettings(250, 90, TableLock: true));
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AStatedBatchSizeBelowOneIsRefusedNamingIt()
    {
        var created = Factory().Create(Configuration(batchSize: 0), resolvedSecret: null);

        created.IsSuccess.ShouldBeFalse();
        created.CurrentMessage.ShouldNotBeNull().ShouldContain("BulkCopyBatchSize");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AConnectionThatStatesNoTableLockFromAFactoryBuiltWithoutItsTypeIsNotBuilt()
    {
        var created = Factory(tableLockDefault: null).Create(Configuration(), resolvedSecret: null);

        created.IsSuccess.ShouldBeFalse();
        created.CurrentMessage.ShouldNotBeNull().ShouldContain("BulkCopyTableLock");
    }
}
