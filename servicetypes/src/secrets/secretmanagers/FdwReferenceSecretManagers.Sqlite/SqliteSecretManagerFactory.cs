using System;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.ServiceTypes;
using FdwReferenceSecretManagers.Sqlite.Configuration;
using FdwReferenceSecretManagers.Sqlite.Logging;
using FdwReferenceSecretManagers.Sqlite.Services;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Fdw.Services;
using Fdw.Conventions;

namespace FdwReferenceSecretManagers.Sqlite;

/// <summary>
/// Factory for creating <see cref="SqliteSecretManager"/> instances.
/// </summary>
/// <remarks>
/// Opens a transient connection to verify the data source is reachable and ensures
/// the secrets table exists before returning the manager. The manager itself opens
/// per-operation connections via <c>SqliteExecutionContext.CreateConnection()</c>.
/// </remarks>
public sealed class SqliteSecretManagerFactory : ServiceFactoryBase<ISecretManager, SqliteSecretManagerConfiguration>, ISqliteSecretManagerFactory
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<SqliteSecretManagerFactory> _logger;
    /// <summary>
    /// Gets the command timeout, in whole seconds, of a secret manager that states none: the default declared on its secret manager type and handed to
    /// the factory when the type registers it (FDW-4904). Null when the factory was built without its type: a secret manager must then state its own.
    /// </summary>
    public int? DefaultCommandTimeoutSeconds { get; init; }

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteSecretManagerFactory"/> class.
    /// </summary>
    /// <param name="loggerFactory">The logger factory for creating service loggers.</param>
    public SqliteSecretManagerFactory(ILoggerFactory? loggerFactory)
    {
        _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
        _logger = _loggerFactory.CreateLogger<SqliteSecretManagerFactory>();
    }

    /// <inheritdoc/>
    public Task<IGenericResult<ISecretManager>> CreateSecretManager(SqliteSecretManagerConfiguration configuration)
        => CreateSecretManagerInternal(configuration, configuration.Name);

    private async Task<IGenericResult<ISecretManager>> CreateSecretManagerInternal(
        SqliteSecretManagerConfiguration configuration, string secretManagerName)
    {
        SqliteSecretManagerLogger.TraceCreateSecretManagerEntry(_logger);

        var effectiveName = secretManagerName.Length > 0 ? secretManagerName : configuration.Id.ToString();

        try
        {
            SqliteSecretManagerLogger.CreatingSecretManager(_logger, effectiveName);

            // No number in code (FDW-4904): the command timeout is the secret manager's own, else the default its secret manager type declares,
            // which a host changes at registration; a factory built without its type has none, and one that states none is refused, naming it.
            var commandTimeout = DeclaredSeconds.Effective(configuration.CommandTimeoutSeconds, DefaultCommandTimeoutSeconds, "Sqlite secret manager", nameof(SqliteSecretManagerConfiguration.CommandTimeoutSeconds), _logger);
            if (commandTimeout.IsFailure)
            {
                return commandTimeout.ToNewResult<ISecretManager>();
            }

            var ensureResult = await EnsureTableExists(configuration, commandTimeout.Value).ConfigureAwait(false);
            if (ensureResult.IsFailure)
            {
                return ensureResult.ToNewResult<ISecretManager>();
            }

            var serviceLogger = _loggerFactory.CreateLogger<SqliteSecretManager>();
            var service = new SqliteSecretManager(serviceLogger, configuration, commandTimeout.Value, effectiveName);

            SqliteSecretManagerLogger.SecretManagerCreated(_logger, effectiveName);
            return GenericResult<ISecretManager>.Success(service);
        }
        catch (Exception ex)
        {
            return GenericResult<ISecretManager>.Failure(
                SqliteSecretManagerLogger.CreationFailed(_logger, ex, ex.Message));
        }
    }

    private async Task<IGenericResult> EnsureTableExists(SqliteSecretManagerConfiguration configuration, int commandTimeoutSeconds)
    {
        SqliteSecretManagerLogger.EnsuringTable(_logger, configuration.TableName, configuration.DataSource);

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = configuration.DataSource
        }.ToString();

        var conn = new SqliteConnection(connectionString);
        await using (conn.ConfigureAwait(false))
        {
            await conn.OpenAsync().ConfigureAwait(false);

            var cmd = conn.CreateCommand();
            await using (cmd.ConfigureAwait(false))
            {
                cmd.CommandTimeout = commandTimeoutSeconds;
                cmd.CommandText =
                    $"CREATE TABLE IF NOT EXISTS \"{configuration.TableName}\" (" +
                    $"\"RowId\" TEXT NOT NULL DEFAULT (lower(hex(randomblob(16)))), " +
                    $"\"SecretKey\" TEXT NOT NULL, " +
                    $"\"SecretValue\" TEXT NOT NULL, " +
                    $"\"Version\" INTEGER NOT NULL DEFAULT 1, " +
                    $"\"SecretType\" TEXT NOT NULL DEFAULT 'Password', " +
                    $"\"Description\" TEXT NULL, " +
                    $"\"ExpiresAt\" TEXT NULL, " +
                    $"\"CreateDate\" TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ', 'now')), " +
                    $"\"ModifyDate\" TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%SZ', 'now')), " +
                    $"\"IsCurrent\" INTEGER NOT NULL DEFAULT 1, " +
                    $"\"IsDeleted\" INTEGER NOT NULL DEFAULT 0, " +
                    $"CONSTRAINT \"PK_{configuration.TableName}\" PRIMARY KEY (\"RowId\")" +
                    $"); " +
                    // Why: Partial unique index enforces one current, non-deleted row per SecretKey —
                    // matching the SQL Server version-on-write constraint (IsCurrent=1 AND IsDeleted=0).
                    $"CREATE UNIQUE INDEX IF NOT EXISTS \"IX_{configuration.TableName}_Current\" " +
                    $"ON \"{configuration.TableName}\" (\"SecretKey\") " +
                    $"WHERE \"IsCurrent\" = 1 AND \"IsDeleted\" = 0";

                await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);

                SqliteSecretManagerLogger.TableCreated(_logger, configuration.TableName, configuration.DataSource);
                return GenericResult.Success();
            }
        }
    }

    /// <inheritdoc/>
    public Task<IGenericResult<ISecretManager>> CreateSecretManager(IGenericConfiguration configuration)
    {
        SqliteSecretManagerLogger.TraceCreateSecretManagerGenericEntry(_logger);

        if (configuration is SqliteSecretManagerConfiguration typed)
            return CreateSecretManagerInternal(typed, typed.Name);

        var actualType = configuration?.GetType().Name ?? LogPlaceholders.NullName;
        return Task.FromResult<IGenericResult<ISecretManager>>(
            GenericResult<ISecretManager>.Failure(
                SqliteSecretManagerLogger.InvalidConfigurationType(
                    _logger,
                    nameof(SqliteSecretManagerConfiguration),
                    actualType)));
    }

    #region IServiceFactory Implementation

#pragma warning disable VSTHRD002

    /// <inheritdoc/>
    public override IGenericResult<ISecretManager> Create(SqliteSecretManagerConfiguration configuration)
    {
        return CreateSecretManager(configuration).GetAwaiter().GetResult();
    }

    /// <inheritdoc/>
    IGenericResult<ISecretManager> IServiceFactory<ISecretManager>.Create(IGenericConfiguration configuration)
    {
        return CreateSecretManager(configuration).GetAwaiter().GetResult();
    }



#pragma warning restore VSTHRD002

    #endregion
}
