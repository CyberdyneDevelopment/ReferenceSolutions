using Fdw.Services.Connections.Sql;
using Fdw.Services;
using System;
using Fdw.Commands.Data.Abstractions.Logging;
using System.Linq;
using System.Collections.Generic;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.PostgreSql.Authentication;
using Fdw.Services.Connections.PostgreSql.Logging;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.ServiceTypes;
using FdwReferenceConnections.PostgreSql.Logging;
using FdwReferenceConnections.PostgreSql.SslModes;
using Microsoft.Extensions.Logging;
using Npgsql;

using Fdw.Services.Connections.PostgreSql;


namespace FdwReferenceConnections.PostgreSql;

/// <summary>
/// Factory for creating PostgreSQL connection instances.
/// </summary>
public sealed class PostgreSqlConnectionFactory : ServiceFactoryBase<IGenericConnection, PostgreSqlConnectionConfiguration>, IPostgreSqlConnectionFactory
{
    private readonly ILogger<PostgreSqlConnectionFactory> _logger;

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

    /// <summary>
    /// Gets the connect timeout, in whole seconds, of a connection that states none: the default declared on the connection type and handed to the
    /// factory when the type registers it (FDW-4904). Null when the factory was built without its type: a connection must then state its own.
    /// </summary>
    public int? DefaultConnectionTimeoutSeconds { get; init; }
    private readonly ILogger<PostgreSqlConnection> _connectionLogger;
    // Why: the factory owns secret resolution, exactly as HttpConnectionFactory owns its
    // IHttpClientFactory — PostgreSqlConnectionType registers what this factory needs. Null only on the
    // provider-less constructor below, and the authentication type decides whether that matters.
    private readonly ISecretManagerProvider? _secretManagerProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgreSqlConnectionFactory"/> class that resolves
    /// secrets through the supplied secret-manager provider.
    /// </summary>
    /// <param name="logger">The logger for factory operations.</param>
    /// <param name="connectionLogger">The logger for connection instances.</param>
    /// <param name="secretManagerProvider">The secret-manager provider, resolved by name per connection.</param>
    public PostgreSqlConnectionFactory(
        ILogger<PostgreSqlConnectionFactory> logger,
        ILogger<PostgreSqlConnection> connectionLogger,
        ISecretManagerProvider secretManagerProvider)
    {
        _logger = logger;
        _connectionLogger = connectionLogger;
        _secretManagerProvider = secretManagerProvider;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgreSqlConnectionFactory"/> class with no
    /// secret-manager provider — usable only for connections whose authentication needs no secret.
    /// </summary>
    /// <param name="logger">The logger for factory operations.</param>
    /// <param name="connectionLogger">The logger for connection instances.</param>
    public PostgreSqlConnectionFactory(
        ILogger<PostgreSqlConnectionFactory> logger,
        ILogger<PostgreSqlConnection> connectionLogger)
    {
        _logger = logger;
        _connectionLogger = connectionLogger;
        _secretManagerProvider = null;
    }




    /// <summary>
    /// Creates a PostgreSQL connection using the typed configuration.
    /// </summary>
    public override IGenericResult<IGenericConnection> Create(PostgreSqlConnectionConfiguration configuration)
        => Create(configuration, resolvedSecret: null);

    /// <summary>
    /// Creates a PostgreSQL connection from the typed configuration and an already-fetched secret.
    /// </summary>
    /// <param name="configuration">The connection configuration.</param>
    /// <param name="resolvedSecret">The value read for this connection's declared secret, or null.</param>
    /// <returns>The connection, or a structured failure.</returns>
    /// <remarks>
    /// Synchronous, and every other Create lands here. Fetching the secret is the implementation
    /// provider's job; this only builds, and building never needs to await. The authentication type
    /// still produces the secret portion of the connection string from the value it is handed.
    /// </remarks>
    public IGenericResult<IGenericConnection> Create(
        PostgreSqlConnectionConfiguration configuration,
        string? resolvedSecret)
    {
        var connectionName = configuration?.Name ?? string.Empty;
        PostgreSqlConnectionLog.TraceFactoryCreateEntry(_logger, connectionName.Length > 0 ? connectionName : configuration?.Id.ToString() ?? "null");

        if (configuration == null)
        {
            return GenericResult<IGenericConnection>.Failure(
                PostgreSqlConnectionLog.ConfigurationNull(_logger));
        }

        try
        {
            PostgreSqlConnectionLog.BuildingConnectionString(_logger, connectionName);

            var authTypeName = configuration.AuthenticationType;
            if (string.IsNullOrEmpty(authTypeName))
            {
                return GenericResult<IGenericConnection>.Failure(
                    PostgreSqlConnectionLog.AuthenticationTypeNotSpecified(_logger, connectionName));
            }

            // Never defaulted (FDW-1152): how many rows an insert runs serially before it takes the bulk route is stated in the
            // connection's configuration, and a connection that does not state it is refused, naming it.
            if (configuration.MaxSerialInsert <= 0)
            {
                return GenericResult<IGenericConnection>.Failure(DatabaseCommandLog.MaxSerialInsertNotStated(_logger, connectionName));
            }

            // Never defaulted (FDW-4267): the connection type hands its factory the default of MaxParametersBeforeTempTable when it registers, and every connection
            // translates under that setting; a factory built without one is refused, naming the kind.
            if (DefaultMaxParametersBeforeTempTable is not { } declaredDefault)
            {
                return GenericResult<IGenericConnection>.Failure(
                    DatabaseCommandLog.MaxParametersBeforeTempTableNotDeclared(_logger, "PostgreSql"));
            }

            // No number in code (FDW-4904): the command and connect timeouts are the connection's own, else the defaults its connection type
            // declares, which a host changes at registration. A factory built without its type has none, and a connection that states none is refused.
            var commandTimeout = DeclaredSeconds.Effective(configuration.CommandTimeout, DefaultCommandTimeoutSeconds, "PostgreSql", nameof(PostgreSqlConnectionConfiguration.CommandTimeout), _logger);
            if (commandTimeout.IsFailure)
            {
                return commandTimeout.ToNewResult<IGenericConnection>();
            }

            var connectTimeout = DeclaredSeconds.Effective(configuration.ConnectionTimeout, DefaultConnectionTimeoutSeconds, "PostgreSql", nameof(PostgreSqlConnectionConfiguration.ConnectionTimeout), _logger);
            if (connectTimeout.IsFailure)
            {
                return connectTimeout.ToNewResult<IGenericConnection>();
            }

            // FDW-4153: the stated SslMode is one of the PostgreSqlSslModes options; none, or a name that is none of them, is refused.
            var sslMode = PostgreSqlSslModes.ByName(configuration.SslMode);
            if (ReferenceEquals(sslMode, PostgreSqlSslModes.NotFound))
            {
                return GenericResult<IGenericConnection>.Failure(
                    PostgreSqlSslModeLogger.SslModeUnknown(
                        _logger, connectionName, configuration.SslMode, string.Join(", ", PostgreSqlSslModes.All().Select(mode => mode.Name))));
            }

            var authValues = NormalizeAuthValues(configuration.AdditionalProperties);
            var auth = PostgreSqlAuthenticationTypes.ByName(authTypeName);

            // The authentication type builds the secret portion from the value the provider fetched.
            // A type that declares no secret ignores it; one that does gets what it asked for.
            var identity = PostgreSqlConnectionString.Identity(configuration, auth, authValues, resolvedSecret, _logger);
            if (!identity.IsSuccess)
            {
                return identity.ToNewResult<IGenericConnection>();
            }

            var connectionString = ApplyOptions(identity.Value!, configuration, commandTimeout.Value, connectTimeout.Value, sslMode).ConnectionString;

            // Create NpgsqlConnection - connection string goes out of scope after this
            var npgsqlConnection = new NpgsqlConnection(connectionString);

            var connection = new PostgreSqlConnection(_connectionLogger, configuration, npgsqlConnection, connectionName, commandTimeout.Value)
            {
                TranslationSettings = TranslationSettings.Resolve(configuration.MaxParametersBeforeTempTable, declaredDefault),
            };

            PostgreSqlConnectionLog.ConnectionCreated(_logger, connectionName, configuration.Host, configuration.Port, configuration.Database);

            return GenericResult<IGenericConnection>.Success(connection);
        }
        catch (NpgsqlException ex)
        {
            return GenericResult<IGenericConnection>.Failure(
                ExceptionResultExtensions.FlattenException(ex).Prepend(PostgreSqlConnectionLog.CreationFailed(_logger, ex, connectionName)));
        }
        catch (InvalidOperationException ex)
        {
            return GenericResult<IGenericConnection>.Failure(
                PostgreSqlConnectionLog.CreationFailed(_logger, ex, connectionName));
        }
        catch (ArgumentException ex)
        {
            return GenericResult<IGenericConnection>.Failure(
                PostgreSqlConnectionLog.CreationFailed(_logger, ex, connectionName));
        }
    }


    /// <summary>
    /// Sets the connection's options on the builder that already carries its host, database and authentication.
    /// </summary>
    /// <remarks>
    /// Every value is a typed <see cref="NpgsqlConnectionStringBuilder"/> property, which quotes it. No connection string is made by text.
    /// </remarks>
    private static NpgsqlConnectionStringBuilder ApplyOptions(
        NpgsqlConnectionStringBuilder builder, PostgreSqlConnectionConfiguration configuration, int commandTimeoutSeconds, int connectTimeoutSeconds, IPostgreSqlSslMode sslMode)
    {
        builder.Timeout = connectTimeoutSeconds;
        builder.CommandTimeout = commandTimeoutSeconds;
        builder.SslMode = sslMode.NpgsqlMode;
        builder.MinPoolSize = configuration.MinPoolSize;
        builder.MaxPoolSize = configuration.MaxPoolSize;
        return builder;
    }

    private static string? GetAuthValue(PostgreSqlConnectionConfiguration config, string key)
    {
        if (config.AdditionalProperties is null) return null;
        return config.AdditionalProperties.TryGetValue(key, out var value) ? value : null;
    }

    private static Dictionary<string, string?> NormalizeAuthValues(IDictionary<string, string?>? source)
    {
        if (source is Dictionary<string, string?> { Comparer: StringComparer ci } d && ReferenceEquals(ci, StringComparer.OrdinalIgnoreCase))
            return d;
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (source is null) return result;
        foreach (var kv in source) result[kv.Key] = kv.Value;
        return result;
    }

}
