using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSecretManagers.Sqlite.Tests;

/// <summary>
/// The command timeout of a SQLite secret manager is its own, else the default its secret manager type declares, which a host changes at
/// registration (FDW-4904).
/// </summary>
public sealed class SqliteSecretManagerCommandTimeoutTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"secret-timeout-{Guid.NewGuid():N}.db");

    private SqliteSecretManagerConfiguration Configuration(int? commandTimeoutSeconds)
        => new() { Id = Guid.NewGuid(), DataSource = _dbPath, TableName = "Secret", CommandTimeoutSeconds = commandTimeoutSeconds };

    private static SqliteSecretManagerFactory Factory(int? declaredTimeout)
        => new(NullLoggerFactory.Instance) { DefaultCommandTimeoutSeconds = declaredTimeout };

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ASecretManagerThatStatesATimeoutIsBuilt()
    {
        var created = await Factory(60).CreateSecretManager(Configuration(45));

        created.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ASecretManagerThatStatesNoTimeoutIsBuiltFromTheTypesDefault()
    {
        var created = await Factory(60).CreateSecretManager(Configuration(null));

        created.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ASecretManagerThatStatesNoTimeoutFromAFactoryBuiltWithoutItsTypeIsNotBuiltAndTheFailureNamesTheField()
    {
        var created = await Factory(null).CreateSecretManager(Configuration(null));

        created.IsFailure.ShouldBeTrue();
        created.Messages[^1].Code.ShouldBe("ABSTRACTIONS3-61028");
        created.Messages[^1].Message.ShouldContain(nameof(SqliteSecretManagerConfiguration.CommandTimeoutSeconds));
        File.Exists(_dbPath).ShouldBeFalse();
    }
}
