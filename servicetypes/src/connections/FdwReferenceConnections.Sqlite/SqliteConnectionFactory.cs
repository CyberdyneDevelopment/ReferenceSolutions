using Fdw.Services.Connections.Sql;
using Fdw.Services;
using System;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Data.Sqlite.Logging;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.ServiceTypes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Fdw.Services.Connections.Sqlite;
using Fdw.Commands.Data.Abstractions.Logging;

namespace FdwReferenceConnections.Sqlite;

/// <summary>
/// Factory for creating SQLite connection instances.
/// </summary>
public sealed class SqliteConnectionFactory : ServiceFactoryBase<IGenericConnection, SqliteConnectionConfiguration>, ISqliteConnectionFactory
{
    private readonly ILogger<SqliteConnectionFactory> _logger;

    /// <summary>
    /// Gets the default for the number of parameters a key list carries before it goes to a table the statement joins on, declared on the connection type's
    /// service type option and handed to the factory when the type registers it (FDW-4267). A connection whose configuration states its own number takes that one.
    /// Null when the factory was built without a connection type: the connections it builds then keep every value a parameter.
    /// </summary>
    public int? DefaultMaxParametersBeforeTempTable { get; init; }

    /// <summary>
    /// Gets the command timeout, in whole seconds, of a connection that states none: the default declared on the connection type and handed to the
    /// factory when the type registers it (FDW-4904). Null when the factory was built without its type: a connection must then state its own.
    /// </summary>
    public int? DefaultCommandTimeoutSeconds { get; init; }
    private readonly ILogger<SqliteConnection> _connectionLogger;
    // Why: the factory owns secret resolution, exactly as HttpConnectionFactory owns its
    // IHttpClientFactory — SqliteConnectionType registers what this factory needs. Null only on the
    // provider-less constructor below, and the authentication type decides whether that matters.
    private readonly ISecretManagerProvider? _secretManagerProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteConnectionFactory"/> class that resolves
    /// secrets through the supplied secret-manager provider.
    /// </summary>
    /// <param name="logger">The logger for factory operations.</param>
    /// <param name="connectionLogger">The logger for connection instances.</param>
    /// <param name="secretManagerProvider">The secret-manager provider, resolved by name per connection.</param>
    public SqliteConnectionFactory(
        ILogger<SqliteConnectionFactory> logger,
        ILogger<SqliteConnection> connectionLogger,
        ISecretManagerProvider secretManagerProvider)
    {
        _logger = logger ?? NullLogger<SqliteConnectionFactory>.Instance;
        _connectionLogger = connectionLogger ?? NullLogger<SqliteConnection>.Instance;
        _secretManagerProvider = secretManagerProvider;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteConnectionFactory"/> class with no
    /// secret-manager provider — usable only for connections whose authentication needs no secret.
    /// </summary>
    /// <param name="logger">The logger for factory operations.</param>
    /// <param name="connectionLogger">The logger for connection instances.</param>
    public SqliteConnectionFactory(
        ILogger<SqliteConnectionFactory> logger,
        ILogger<SqliteConnection> connectionLogger)
    {
        _logger = logger ?? NullLogger<SqliteConnectionFactory>.Instance;
        _connectionLogger = connectionLogger ?? NullLogger<SqliteConnection>.Instance;
        _secretManagerProvider = null;
    }


    /// <inheritdoc/>
    public override IGenericResult<IGenericConnection> Create(SqliteConnectionConfiguration configuration)
        => Create(configuration, resolvedSecret: null);

    /// <summary>
    /// Creates the connection from the typed configuration and an already-fetched secret.
    /// </summary>
    /// <param name="configuration">The connection configuration.</param>
    /// <param name="resolvedSecret">The encryption key this connection declared, or null for None auth.</param>
    /// <returns>The connection, or a structured failure.</returns>
    /// <remarks>
    /// Synchronous, and every other Create lands here. Fetching the key is the implementation
    /// provider's job; this only builds. An authentication method that needs a key and is handed
    /// none still fails loud — it just fails here rather than by refusing to try.
    /// </remarks>
    public IGenericResult<IGenericConnection> Create(
        SqliteConnectionConfiguration configuration,
        string? resolvedSecret)
    {
        SqliteConnectionLog.TraceFactoryCreateEntry(_logger, configuration?.GetType().Name ?? "null");

        if (configuration is null)
            return GenericResult<IGenericConnection>.Failure(SqliteConnectionLog.ConfigurationNull(_logger));

        // Never defaulted (FDW-4267): the connection type hands its factory the default of MaxParametersBeforeTempTable when it registers, and every connection
        // translates under that setting; a factory built without one is refused, naming the kind.
        if (DefaultMaxParametersBeforeTempTable is not { } declaredDefault)
            return GenericResult<IGenericConnection>.Failure(DatabaseCommandLog.MaxParametersBeforeTempTableNotDeclared(_logger, "Sqlite"));

        if (AuthMethodNeedsSecret(configuration) && string.IsNullOrEmpty(resolvedSecret))
            return GenericResult<IGenericConnection>.Failure(
                SqliteConnectionLog.SecretManagerNotFound(
                    _logger,
                    EffectiveName(configuration, configuration.Name),
                    configuration.AuthenticationType));

        return Build(configuration, configuration.Name, resolvedSecret, declaredDefault);
    }

    // A configuration of this connection type is read as it is; any other (or none) is no typed configuration, and the caller refuses it.
    private static (SqliteConnectionConfiguration? Typed, string Name) Unwrap(IGenericConfiguration? configuration)
        => configuration as SqliteConnectionConfiguration is { } typed ? (typed, typed.Name) : (null, string.Empty);

    private static string EffectiveName(SqliteConnectionConfiguration configuration, string connectionName)
        => connectionName.Length > 0 ? connectionName : configuration.Id.ToString();

    // Why: the auth method decides whether a secret is needed — None does not, EncryptionKey does.
    private static bool AuthMethodNeedsSecret(SqliteConnectionConfiguration configuration)
        => !string.IsNullOrEmpty(configuration.AuthenticationType)
           && !string.Equals(configuration.AuthenticationType, "None", StringComparison.OrdinalIgnoreCase);


    private IGenericResult<IGenericConnection> Build(SqliteConnectionConfiguration configuration, string connectionName, string? password, int declaredDefault)
    {
        var effectiveName = EffectiveName(configuration, connectionName);
        if (string.IsNullOrWhiteSpace(configuration.DataSource))
            return GenericResult<IGenericConnection>.Failure(
                SqliteConnectionLog.DataSourceMissing(_logger, effectiveName));

        // No number in code (FDW-4904): the command timeout is the connection's own, else the default its connection type declares, which a host
        // changes at registration. A factory built without its type has none, and a connection that states none is refused, naming it.
        var commandTimeout = DeclaredSeconds.Effective(configuration.DefaultTimeout, DefaultCommandTimeoutSeconds, "Sqlite", nameof(SqliteConnectionConfiguration.DefaultTimeout), _logger);
        if (commandTimeout.IsFailure)
            return commandTimeout.ToNewResult<IGenericConnection>();

        try
        {

            var connectionString = BuildConnectionString(configuration, commandTimeout.Value, password);
            return GenericResult<IGenericConnection>.Success(
                new SqliteConnection(_connectionLogger, configuration, connectionString)
                {
                    TranslationSettings = TranslationSettings.Resolve(null, declaredDefault),
                });
        }
        catch (Exception ex)
        {
            return GenericResult<IGenericConnection>.Failure(
                SqliteConnectionLog.CreationFailedWithException(_logger, ex, effectiveName));
        }
    }

    // internal only so the offline tests can read the string the driver is given.
    internal static string BuildConnectionString(SqliteConnectionConfiguration configuration, int commandTimeoutSeconds, string? password)
    {
        // Typed properties of the provider's builder, which quotes each value: the data source and the password are values and nothing else.
        var builder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder { DataSource = configuration.DataSource };

        // A mode or cache the connection does not state is left to the driver, as it was when the string was written by text; one it states
        // that is not a name the driver takes is refused.
        if (!string.IsNullOrEmpty(configuration.Mode) && !string.Equals(configuration.Mode, "ReadWriteCreate", StringComparison.OrdinalIgnoreCase))
            builder.Mode = Enum.TryParse<Microsoft.Data.Sqlite.SqliteOpenMode>(configuration.Mode, ignoreCase: true, out var mode)
                ? mode
                : throw new ArgumentException("The connection's Mode is not a SQLite open mode.", nameof(configuration));

        if (!string.IsNullOrEmpty(configuration.Cache) && !string.Equals(configuration.Cache, "Default", StringComparison.OrdinalIgnoreCase))
            builder.Cache = Enum.TryParse<Microsoft.Data.Sqlite.SqliteCacheMode>(configuration.Cache, ignoreCase: true, out var cache)
                ? cache
                : throw new ArgumentException("The connection's Cache is not a SQLite cache mode.", nameof(configuration));

        if (configuration.ForeignKeys)
            builder.ForeignKeys = true;

        // Always written: SqliteCommand takes its timeout from the connection, so the stored value is what a command and a script get,
        // not whatever the driver defaults to (FDW-3279).
        builder.DefaultTimeout = commandTimeoutSeconds;

        if (!string.IsNullOrEmpty(password))
            builder.Password = password;

        return builder.ConnectionString;
    }

}
