using Fdw.Configuration;
using Fdw.Data.MsSql;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Sql;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Configuration;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests.RealMsSql;

/// <summary>
/// One table on a real SQL Server whose security policy shows and takes only the rows of the person in the session (FDW-10424), in a schema of its own that
/// is dropped after the tests, and the configuration gateway a host has for a store it declares over it.
/// </summary>
/// <remarks>The connection string comes from <c>FDW_TEST_MSSQL_CONNECTION</c>. When it is not set a test reports a visible skip.</remarks>
public sealed class RealMsSqlOwnedRowsFixture : IAsyncLifetime
{
    /// <summary>The declared store, and the connection of the same name.</summary>
    public const string Store = "ChatDb";

    private readonly string? _connectionString = Environment.GetEnvironmentVariable(RealMsSqlKeysFixture.ConnectionVariable);
    private readonly string _schema = $"d10424_{Guid.NewGuid():N}"[..15];

    /// <summary>Gets the first person.</summary>
    public Guid Ann { get; } = Guid.NewGuid();

    /// <summary>Gets the second person.</summary>
    public Guid Bo { get; } = Guid.NewGuid();

    /// <summary>Gets the address of the table.</summary>
    public DataStoreTarget Messages => new(Store, _schema, "Message");

    /// <summary>Skips the calling test visibly when no SQL Server was configured.</summary>
    public void RequireDatabase()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
            Assert.Skip($"Set {RealMsSqlKeysFixture.ConnectionVariable} to a dev SQL Server connection string to run the real-MsSql row security tests.");
    }

    /// <summary>Builds the gateways of a host that declares the store, with the cache on, for the person <paramref name="caller"/> holds.</summary>
    public IConfigurationGatewayProvider Gateways(IAuthenticationContextAccessor caller)
    {
        var configuration = new MsSqlConnectionConfiguration
        {
            Name = Store, Implementation = "MsSql", Server = "localhost", Port = 1433, Encrypt = true, EnableConnectionPooling = true, MaxPoolSize = 100,
            DefaultSchema = "dbo", MaxSerialInsert = 1000, CommandTimeoutSeconds = 30,
        };
        var connection = new MsSqlConnection(
            NullLogger<MsSqlConnection>.Instance, configuration, _connectionString!, commandTimeoutSeconds: 30, authenticationContextAccessor: caller)
        {
            TranslationSettings = new TranslationSettings(50),
            ProbeTimeoutSeconds = 5,
            SessionContextApplyTimeoutSeconds = 5,
            BulkCopySettings = new MsSqlBulkCopySettings(1000, 300, TableLock: false),
        };
        var connections = new Mock<IImplementationServiceProvider<IGenericConnection, IConnectionImplementationConfiguration>>();
        connections.Setup(c => c.Create(It.IsAny<IConnectionImplementationConfiguration>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IGenericConnection>.Success(connection));

        var gateways = new ConfigurationGatewayProvider();
        gateways.Register(new ConfigurationGateway(
            Store,
            connections.Object,
            new ConfigurationSchema { Connections = { configuration }, DataStores = { DeclaredStore() } },
            NullLogger<ConfigurationGateway>.Instance,
            new DataGatewayResultCache(new MemoryCache(new MemoryCacheOptions()), NullLoggerFactory.Instance),
            new MainDataGatewayConfiguration { IsEnabled = true, EnableCache = true },
            caller)).IsSuccess.ShouldBeTrue();
        return gateways;
    }

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
            return;

        await Exec($"CREATE SCHEMA [{_schema}]");
        await Exec($"CREATE TABLE [{_schema}].[Message] ([Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY, [OwnerId] UNIQUEIDENTIFIER NOT NULL, [Body] NVARCHAR(100) NOT NULL)");
        await Exec($"INSERT INTO [{_schema}].[Message] VALUES (NEWID(), '{Ann}', N'from Ann'), (NEWID(), '{Bo}', N'from Bo')");
        await Exec(
            $"CREATE FUNCTION [{_schema}].[fn_Own](@OwnerId UNIQUEIDENTIFIER) RETURNS TABLE WITH SCHEMABINDING AS "
            + "RETURN SELECT 1 AS Allowed WHERE @OwnerId = TRY_CONVERT(UNIQUEIDENTIFIER, SESSION_CONTEXT(N'UserId'))");
        await Exec(
            $"CREATE SECURITY POLICY [{_schema}].[OwnRows] "
            + $"ADD FILTER PREDICATE [{_schema}].[fn_Own]([OwnerId]) ON [{_schema}].[Message], "
            + $"ADD BLOCK PREDICATE [{_schema}].[fn_Own]([OwnerId]) ON [{_schema}].[Message] AFTER INSERT WITH (STATE = ON)");
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
            return;

        await Exec($"DROP SECURITY POLICY IF EXISTS [{_schema}].[OwnRows]");
        await Exec($"DROP FUNCTION IF EXISTS [{_schema}].[fn_Own]");
        await Exec($"DROP TABLE IF EXISTS [{_schema}].[Message]");
        await Exec($"DROP SCHEMA IF EXISTS [{_schema}]");
    }

    private DataStoreImplementationConfiguration DeclaredStore() => new()
    {
        Id = Guid.NewGuid(),
        Name = Store,
        // Asked of the store kind, which also loads the assembly that registers it before the gateway looks the kind up.
        Implementation = new MsSqlDataStoreType().Name,
        Paths =
        [
            new DataPathConfiguration
            {
                Id = Guid.NewGuid(),
                Name = _schema,
                Containers =
                [
                    new DataContainerConfiguration
                    {
                        Id = Guid.NewGuid(),
                        Name = "Message",
                        TypeId = "Table",
                        Fields =
                        [
                            new DataContainerFieldConfiguration { Id = Guid.NewGuid(), Name = "Id", Ordinal = 0, DataType = "uniqueidentifier" },
                            new DataContainerFieldConfiguration { Id = Guid.NewGuid(), Name = "OwnerId", Ordinal = 1, DataType = "uniqueidentifier" },
                            new DataContainerFieldConfiguration { Id = Guid.NewGuid(), Name = "Body", Ordinal = 2, DataType = "nvarchar", MaxLength = 100 },
                        ],
                    },
                ],
            },
        ],
    };

    private async Task Exec(string sql)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(CancellationToken.None);
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }
}
