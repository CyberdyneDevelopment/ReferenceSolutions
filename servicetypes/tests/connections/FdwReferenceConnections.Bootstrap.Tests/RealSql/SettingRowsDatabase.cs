using System.Text.RegularExpressions;
using Fdw.Data.MsSql;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Connections.Sql;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Configuration;
using FdwReferenceConnections.MsSql;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Bootstrap.Tests.RealSql;

/// <summary>
/// A scratch ConfigurationDb with the setting tables and their row filter as the databases repository declares them, one platform setting, and each of two
/// tenants' own tenant, organization and role rows of that setting. It also holds the data store and visibility group tables, empty. It is read by a login that
/// is not the owner, as an application is.
/// </summary>
/// <remarks>
/// <c>FDW_TEST_MSSQL_CONNECTION</c> is a dev SQL Server login that may create a database and a login; <c>FDW_TEST_DATABASES_PATH</c> is the databases checkout.
/// Without both, a test reports a visible skip.
/// </remarks>
public sealed class SettingRowsDatabase : IAsyncLifetime
{
    /// <summary>The setting every level holds a value of.</summary>
    public const string Setting = "Test.Setting";

    /// <summary>The role that holds a value of the setting in each tenant.</summary>
    public const string Role = "Auditor";

    /// <summary>The platform's value.</summary>
    public const string PlatformValue = "platform";

    private const string Store = "PlatformConfiguration";

    private readonly string? _server = Environment.GetEnvironmentVariable("FDW_TEST_MSSQL_CONNECTION");
    private readonly string? _databases = Environment.GetEnvironmentVariable("FDW_TEST_DATABASES_PATH");
    private readonly string _database = $"settingreads_{Guid.NewGuid():N}"[..24];
    private readonly string _login = $"settingreads_{Guid.NewGuid():N}"[..24];
    private readonly string _password = $"Aa1!{Guid.NewGuid():N}";

    /// <summary>Gets the first tenant.</summary>
    public SettingTenant First { get; } = new("first");

    /// <summary>Gets the second tenant.</summary>
    public SettingTenant Second { get; } = new("second");

    private bool Configured => !string.IsNullOrWhiteSpace(_server) && !string.IsNullOrWhiteSpace(_databases);

    /// <summary>Skips the calling test visibly when no SQL Server or databases checkout was configured.</summary>
    public void Require()
    {
        if (!Configured)
            Assert.Skip("Set FDW_TEST_MSSQL_CONNECTION and FDW_TEST_DATABASES_PATH to read the settings on a real SQL Server.");
    }

    /// <summary>Builds the configuration gateway of a host over this database, with the cache on, for the person <paramref name="caller"/> holds.</summary>
    public IConfigurationGatewayProvider Gateways(IAuthenticationContextAccessor caller)
    {
        var configuration = new MsSqlConnectionConfiguration
        {
            Name = Store, Implementation = "MsSql", Server = "localhost", Port = 1433, Encrypt = true, EnableConnectionPooling = true, MaxPoolSize = 100,
            DefaultSchema = "dbo", MaxSerialInsert = 1000, CommandTimeoutSeconds = 30,
        };
        var connection = new MsSqlConnection(
            NullLogger<MsSqlConnection>.Instance, configuration, Application(), commandTimeoutSeconds: 30, authenticationContextAccessor: caller)
        {
            TranslationSettings = new TranslationSettings(50),
            ProbeTimeoutSeconds = 5,
            SessionContextApplyTimeoutSeconds = 5,
            BulkCopySettings = new MsSqlBulkCopySettings(1000, 300, TableLock: false),
        };
        var connections = new Mock<IImplementationServiceProvider<IGenericConnection, IConnectionImplementationConfiguration>>();
        connections.Setup(c => c.Create(It.IsAny<IConnectionImplementationConfiguration>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IGenericConnection>.Success(connection));

        // Asked of the store kind, which also loads the assembly that registers it before the schema is read.
        _ = new MsSqlDataStoreType().Name;
        var declared = ShippedSchema().DataStores.Single(store => string.Equals(store.Name, Store, StringComparison.Ordinal));

        var gateways = new ConfigurationGatewayProvider();
        gateways.Register(new ConfigurationGateway(
            Store,
            connections.Object,
            new ConfigurationSchema { Connections = { configuration }, DataStores = { declared } },
            NullLogger<ConfigurationGateway>.Instance,
            new DataGatewayResultCache(new MemoryCache(new MemoryCacheOptions()), NullLoggerFactory.Instance),
            new MainDataGatewayConfiguration { IsEnabled = true, EnableCache = true },
            caller)).IsSuccess.ShouldBeTrue();
        return gateways;
    }

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        if (!Configured)
            return;

        await Run(_server!, $"CREATE DATABASE [{_database}] COLLATE Latin1_General_100_CI_AS_SC_UTF8");
        await Run(_server!, $"CREATE LOGIN [{_login}] WITH PASSWORD = '{_password}', CHECK_POLICY = OFF");
        var database = Owner();
        await Run(database, $"CREATE USER [{_login}] FOR LOGIN [{_login}]; ALTER ROLE db_owner ADD MEMBER [{_login}];");

        foreach (var file in new[]
        {
            "security/rls-schema.sql", "settings/settings.sql", "tenant/tenant.sql",
            "tenant/Tables/tenant.Tenants.sql", "tenant/Tables/tenant.UserTenantsConfiguration.sql", "tenant/Tables/tenant.TenantOrgAccess.sql",
            "security/Tables/security.VisibilityGroup.sql", "security/security.fn_TenantFilter.sql",
            "settings/Tables/settings.ServerSetting.sql", "settings/Tables/settings.ServerSettingConfiguration.sql",
            "settings/Tables/settings.TenantSetting.sql", "settings/Tables/settings.TenantSettingConfiguration.sql",
            "settings/Tables/settings.OrganizationSetting.sql", "settings/Tables/settings.OrganizationSettingConfiguration.sql",
            "settings/Tables/settings.RoleSetting.sql", "settings/Tables/settings.RoleSettingConfiguration.sql",
            "data/data.sql", "data/Tables/data.DataStore.sql",
        })
        {
            var script = await File.ReadAllTextAsync(Ddl(file));
            foreach (var batch in Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
                         .Where(batch => !string.IsNullOrWhiteSpace(batch)))
            {
                await Run(database, batch);
            }
        }

        // The declared policy's read filters on the setting tables. The test only reads, so the write predicates are left out.
        var filters = (await File.ReadAllLinesAsync(Ddl("security/security.SettingsPolicy.sql")))
            .Where(line => Regex.IsMatch(
                line, @"^\s*ADD FILTER PREDICATE .* ON settings\.(Server|Tenant|Organization|Role)Setting(Configuration)?\b", RegexOptions.CultureInvariant))
            .Select(line => line.Trim().TrimEnd(',', ';'))
            .ToList();
        filters.Count.ShouldBe(8);
        await Run(database, $"CREATE SECURITY POLICY security.SettingReads {string.Join(", ", filters)} WITH (STATE = ON)");

        await Run(database, ServerRow());
        await Run(database, TenantRows(First));
        await Run(database, TenantRows(Second));
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (!Configured)
            return;

        await Run(_server!, $"IF DB_ID('{_database}') IS NOT NULL BEGIN ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_database}]; END");
        await using (var pooled = new SqlConnection(Application()))
            SqlConnection.ClearPool(pooled);
        await Run(_server!, $"IF SUSER_ID('{_login}') IS NOT NULL DROP LOGIN [{_login}]");
    }

    // The shipped schema, loaded from a copy with its two database names filled in: the environment variables that hold them are process-wide.
    private ConfigurationSchema ShippedSchema()
    {
        var copy = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.configurationSchema.json");
        File.WriteAllText(copy, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Schemas", "reference-api.configurationSchema.json"))
            .Replace("${databases__devConfigurationDb}", _database, StringComparison.Ordinal)
            .Replace("${databases__devAuthDb}", _database, StringComparison.Ordinal));
        try
        {
            return ConfigurationSchemaLoader.Load(copy);
        }
        finally
        {
            File.Delete(copy);
        }
    }

    private static string ServerRow() =>
        $"""
        INSERT INTO settings.ServerSetting (Id, [Name], Domain, Implementation) VALUES (NEWID(), '{Setting}', 'ServerSetting', 'ServerSetting');
        INSERT INTO settings.ServerSettingConfiguration (ServerSettingRowId, SettingValue, DataType, IsActive)
            VALUES (SCOPE_IDENTITY(), '{PlatformValue}', 'String', 1);
        """;

    private static string TenantRows(SettingTenant tenant) =>
        $"""
        INSERT INTO tenant.Tenants (Id, Slug, [Name], Domain, Implementation, TenantId)
            VALUES ('{tenant.Id:D}', '{tenant.Label}', '{tenant.Label}', 'Tenant', 'Tenant', '{tenant.Id:D}');
        DECLARE @tenantRow INT = SCOPE_IDENTITY();
        INSERT INTO tenant.UserTenantsConfiguration (UserId, TenantId, UserTenantsId) VALUES ('{tenant.UserId:D}', '{tenant.Id:D}', NEWID());

        INSERT INTO settings.TenantSetting (Id, [Name], Domain, Implementation, TenantId)
            VALUES (NEWID(), '{tenant.Id:D}/{Setting}', 'TenantSetting', 'TenantSetting', '{tenant.Id:D}');
        INSERT INTO settings.TenantSettingConfiguration (Id, TenantSettingRowId, SettingName, SettingValue, IsActive, TenantId)
            VALUES (NEWID(), SCOPE_IDENTITY(), '{Setting}', '{tenant.TenantValue}', 1, '{tenant.Id:D}');

        INSERT INTO settings.OrganizationSetting (Id, [Name], Domain, Implementation, TenantId)
            VALUES (NEWID(), '{tenant.OrganizationId:D}/{Setting}', 'OrganizationSetting', 'OrganizationSetting', '{tenant.Id:D}');
        INSERT INTO settings.OrganizationSettingConfiguration (Id, OrganizationSettingRowId, OrganizationId, SettingName, SettingValue, IsActive, TenantId)
            VALUES (NEWID(), SCOPE_IDENTITY(), '{tenant.OrganizationId:D}', '{Setting}', '{tenant.OrganizationValue}', 1, '{tenant.Id:D}');

        INSERT INTO settings.RoleSetting (Id, [Name], Domain, Implementation, TenantId)
            VALUES (NEWID(), '{tenant.Id:D}/{Role}/{Setting}', 'RoleSetting', 'RoleSetting', '{tenant.Id:D}');
        INSERT INTO settings.RoleSettingConfiguration (Id, RoleSettingRowId, TenantRowId, RoleName, SettingName, SettingValue, IsActive, TenantId)
            VALUES (NEWID(), SCOPE_IDENTITY(), @tenantRow, '{Role}', '{Setting}', '{tenant.RoleValue}', 1, '{tenant.Id:D}');
        """;

    private string Ddl(string file) => Path.Combine(_databases!, "ConfigurationDb", file);

    private string Owner() => new SqlConnectionStringBuilder(_server) { InitialCatalog = _database, Pooling = false }.ConnectionString;

    private string Application() => new SqlConnectionStringBuilder(_server)
    {
        InitialCatalog = _database, IntegratedSecurity = false, UserID = _login, Password = _password,
    }.ConnectionString;

    private static async Task Run(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(CancellationToken.None);
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }
}
