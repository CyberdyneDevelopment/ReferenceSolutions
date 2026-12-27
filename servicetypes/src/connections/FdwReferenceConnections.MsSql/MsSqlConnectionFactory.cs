using Fdw.Data.MsSql;
using Fdw.Services.Connections.Sql;
using Fdw.Services;
using System;
using Fdw.Commands.Data.Abstractions.Logging;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.MsSql.Authentication;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.Connections.MsSql;
using Fdw.ServiceTypes;
using FdwReferenceConnections.MsSql.Logging;

namespace FdwReferenceConnections.MsSql;

/// <summary>
/// Factory for creating Microsoft SQL Server connection instances.
/// </summary>
/// <remarks>
/// This factory accepts <see cref="MsSqlConnectionConfiguration"/> and creates
/// <see cref="MsSqlConnection"/> instances with <see cref="SqlConnection"/> objects.
/// The connection string is built using authentication processors and goes out of scope
/// immediately after creating the SqlConnection for security.
/// </remarks>
public sealed class MsSqlConnectionFactory : ServiceFactoryBase<IGenericConnection, MsSqlConnectionConfiguration>, IMsSqlConnectionFactory
{
    private readonly ILogger<MsSqlConnectionFactory> _logger;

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

    /// <summary>
    /// Gets the probe timeout, in whole seconds, of a connection that states none: the default declared on the connection type and handed to the
    /// factory when the type registers it (FDW-4904). Null when the factory was built without its type: a connection must then state its own.
    /// </summary>
    public int? DefaultProbeTimeoutSeconds { get; init; }

    /// <summary>
    /// Gets the separate session context batch's timeout, in whole seconds, of a connection that states none: the default declared on the
    /// connection type and handed to the factory when the type registers it (FDW-4904). Null when the factory was built without its type: a
    /// connection must then state its own.
    /// </summary>
    public int? DefaultSessionContextApplyTimeoutSeconds { get; init; }

    /// <summary>
    /// Gets the bulk copy batch size of a connection that states none: the default declared on the connection type and handed to the factory when
    /// the type registers it (FDW-4959). Null when the factory was built without its type: a connection must then state its own.
    /// </summary>
    public int? DefaultBulkCopyBatchSize { get; init; }

    /// <summary>
    /// Gets the bulk copy timeout, in whole seconds, of a connection that states none: the default declared on the connection type and handed to
    /// the factory when the type registers it (FDW-4959). Null when the factory was built without its type: a connection must then state its own.
    /// </summary>
    public int? DefaultBulkCopyTimeoutSeconds { get; init; }

    /// <summary>
    /// Gets whether a bulk copy of a connection that states no choice takes a table lock: the default declared on the connection type and handed
    /// to the factory when the type registers it (FDW-4959). Null when the factory was built without its type: a connection must then state its own.
    /// </summary>
    public bool? DefaultBulkCopyTableLock { get; init; }

    /// <summary>
    /// Gets the host's decisions about sessions limited to their own database (FDW-10829), handed to the factory when the type registers it. Null when the
    /// factory was built without its type: its connections then keep no answer of the reach check, and none is listed.
    /// </summary>
    public MsSqlSessionLimits? SessionLimits { get; init; }

    private readonly ILogger<MsSqlConnection> _connectionLogger;
    // Why the ACCESSOR and not an IAuthenticationContext: this factory is registered Singleton (the
    // three-phase eager-resolve/cache pattern requires it), so any IAuthenticationContext captured
    // here is captured once, at composition time, when no request or execution flow exists — it is
    // null for the life of the process and every connection it builds computes the deny-everywhere
    // plan. The accessor is AsyncLocal-backed, so a Singleton may hold it and still read the CURRENT
    // logical call flow's context. Connections therefore resolve the context through it at plan
    // time, never at construction.
    private readonly IAuthenticationContextAccessor? _authenticationContextAccessor;
    // Why: the factory owns secret resolution. It is a constructor dependency, exactly as
    // HttpConnectionFactory takes IHttpClientFactory — the option registers what it needs in its own
    // Register. Null only on the provider-less constructor below, and that is a state
    // the authentication type decides whether to care about.
    private readonly ISecretManagerProvider? _secretManagerProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="MsSqlConnectionFactory"/> class that resolves
    /// secrets through the supplied secret-manager provider.
    /// </summary>
    /// <param name="logger">The logger for factory operations.</param>
    /// <param name="connectionLogger">The logger for connection instances.</param>
    /// <param name="secretManagerProvider">The secret-manager provider, resolved by name per connection.</param>
    /// <param name="authenticationContextAccessor">
    /// The ambient accessor connections read the calling principal from at plan time, for RLS
    /// SESSION_CONTEXT injection. Optional: a host whose connection kinds declare no session
    /// contexts never registers one.
    /// </param>
    public MsSqlConnectionFactory(
        ILogger<MsSqlConnectionFactory> logger,
        ILogger<MsSqlConnection> connectionLogger,
        ISecretManagerProvider secretManagerProvider,
        IAuthenticationContextAccessor? authenticationContextAccessor = null)
    {
        _logger = logger;
        _connectionLogger = connectionLogger;
        _secretManagerProvider = secretManagerProvider;
        _authenticationContextAccessor = authenticationContextAccessor;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MsSqlConnectionFactory"/> class with no
    /// secret-manager provider.
    /// </summary>
    /// <param name="logger">The logger for factory operations.</param>
    /// <param name="connectionLogger">The logger for connection instances.</param>
    /// <param name="authenticationContextAccessor">
    /// The ambient accessor connections read the calling principal from at plan time, for RLS
    /// SESSION_CONTEXT injection. Optional: a host whose connection kinds declare no session
    /// contexts never registers one.
    /// </param>
    /// <remarks>
    /// For the connection that reaches PlatformConfiguration, which cannot resolve a secret manager by name
    /// because the provider that would do so reads its own configuration out of the database being
    /// opened. That caller supplies a concrete <see cref="ISecretManager"/> to the matching Create
    /// overload instead. Any authentication type that declares no secret-bearing properties works
    /// here unchanged.
    /// </remarks>
    public MsSqlConnectionFactory(
        ILogger<MsSqlConnectionFactory> logger,
        ILogger<MsSqlConnection> connectionLogger,
        IAuthenticationContextAccessor? authenticationContextAccessor = null)
    {
        _logger = logger;
        _connectionLogger = connectionLogger;
        _secretManagerProvider = null;
        _authenticationContextAccessor = authenticationContextAccessor;
    }


    // The factory is handed the implementation configuration the domain provider dispatched to it.
    // Its Name is the domain row's, which this never sees; ConnectionId is the identity it does carry
    // and the one a reader follows back to the named row.
    // The factory builds from the implementation configuration: Server, Database, Port,
    // InstanceName and AuthenticationType all live there.
    private static MsSqlConnectionConfiguration? Unwrap(IGenericConfiguration configuration)
        => configuration as MsSqlConnectionConfiguration;






    /// <inheritdoc />
    /// <remarks>
    /// The authentication type answers this; the factory only relays. It owns SecretManagerName and
    /// SecretKeyName, so a new authentication type changes nothing here.
    /// </remarks>
    public IGenericResult<SecretRequirement> RequiredSecret(IGenericConfiguration configuration)
        => Unwrap(configuration) is { } typed
            ? MsSqlAuthenticationTypes.ByName(typed.AuthenticationType)
                .RequiredSecret(NormalizeAuthValues(typed.AdditionalProperties), _logger)
            : GenericResult<SecretRequirement>.Failure(
                MsSqlConnectionFactoryLogger.InvalidConfigurationType(
                    _logger, configuration?.GetType().Name ?? "null"));

    /// <inheritdoc />
    public IGenericResult<IGenericConnection> Create(IGenericConfiguration configuration, string? resolvedSecret)
        => Unwrap(configuration) is { } typed
            ? Create(typed, resolvedSecret)
            : GenericResult<IGenericConnection>.Failure(
                MsSqlConnectionFactoryLogger.InvalidConfigurationType(
                    _logger, configuration?.GetType().Name ?? "null"));

    /// <summary>
    /// Creates a SQL Server connection from the flat configuration, with no secret to apply.
    /// </summary>
    /// <param name="configuration">The connection configuration.</param>
    /// <returns>The connection, or a structured failure.</returns>
    public override IGenericResult<IGenericConnection> Create(MsSqlConnectionConfiguration configuration)
        => Create(configuration, resolvedSecret: null);

    /// <summary>
    /// Creates a SQL Server connection from the flat configuration and an already-fetched secret.
    /// </summary>
    /// <param name="configuration">The connection configuration.</param>
    /// <param name="resolvedSecret">The value read for this connection's declared secret, or null.</param>
    /// <returns>The connection, or a structured failure.</returns>
    /// <remarks>
    /// Synchronous, and every other Create overload lands here. The secret arrives as a value
    /// because fetching it is the implementation provider's job -- this only builds, and building
    /// never needs to await. The authentication type still produces the secret portion of the
    /// connection string, from the value it is handed.
    /// </remarks>
    public IGenericResult<IGenericConnection> Create(
        MsSqlConnectionConfiguration configuration,
        string? resolvedSecret)
    {
        if (configuration is null)
            return GenericResult<IGenericConnection>.Failure(
                MsSqlConnectionFactoryLogger.ConfigurationNull(_logger));

        var name = configuration.Name;
        MsSqlConnectionFactoryLogger.TraceCreateEntry(_logger, name);

        if (string.IsNullOrEmpty(configuration.Server))
            return GenericResult<IGenericConnection>.Failure(
                MsSqlConnectionFactoryLogger.ServerNotSpecified(_logger, name));

        if (string.IsNullOrEmpty(configuration.AuthenticationType))
            return GenericResult<IGenericConnection>.Failure(
                MsSqlConnectionFactoryLogger.AuthenticationTypeNotSpecified(_logger, name));

        // Never defaulted (FDW-1152): how many rows an insert runs serially before it takes the bulk route is stated in the
        // connection's configuration, and a connection that does not state it is refused, naming it.
        if (configuration.MaxSerialInsert <= 0)
            return GenericResult<IGenericConnection>.Failure(DatabaseCommandLog.MaxSerialInsertNotStated(_logger, name));

        // Never defaulted (FDW-4267): the connection type hands its factory the default of MaxParametersBeforeTempTable when it registers, and every connection
        // translates under that setting; a factory built without one is refused, naming the kind.
        if (DefaultMaxParametersBeforeTempTable is not { } declaredDefault)
            return GenericResult<IGenericConnection>.Failure(DatabaseCommandLog.MaxParametersBeforeTempTableNotDeclared(_logger, "MsSql"));

        // Never defaulted (FDW-4109): a pooled connection states its pool sizes, and sizes SQL Server cannot use are refused, naming them,
        // where SqlConnectionStringBuilder would otherwise throw on them.
        if (!PoolSizesUsable(configuration))
            return GenericResult<IGenericConnection>.Failure(
                MsSqlConnectionFactoryLogger.PoolSizeNotUsable(_logger, name, configuration.MinPoolSize, configuration.MaxPoolSize));

        // No number in code (FDW-4904): the command and connect timeouts are the connection's own, else the defaults its connection type declares,
        // which a host changes at registration. A factory built without its type has none, and a connection that states none is refused, naming it.
        var commandTimeout = DeclaredSeconds.Effective(configuration.CommandTimeoutSeconds, DefaultCommandTimeoutSeconds, "MsSql", nameof(MsSqlConnectionConfiguration.CommandTimeoutSeconds), _logger);
        if (commandTimeout.IsFailure)
            return commandTimeout.ToNewResult<IGenericConnection>();

        var connectTimeout = DeclaredSeconds.Effective(configuration.ConnectionTimeoutSeconds, DefaultConnectionTimeoutSeconds, "MsSql", nameof(MsSqlConnectionConfiguration.ConnectionTimeoutSeconds), _logger);
        if (connectTimeout.IsFailure)
            return connectTimeout.ToNewResult<IGenericConnection>();

        // The probe's and the separate session context batch's own bounds (FDW-4904), resolved the same way.
        var probeTimeout = DeclaredSeconds.Effective(configuration.ProbeTimeoutSeconds, DefaultProbeTimeoutSeconds, "MsSql", nameof(MsSqlConnectionConfiguration.ProbeTimeoutSeconds), _logger);
        if (probeTimeout.IsFailure)
            return probeTimeout.ToNewResult<IGenericConnection>();

        var applyTimeout = DeclaredSeconds.Effective(configuration.SessionContextApplyTimeoutSeconds, DefaultSessionContextApplyTimeoutSeconds, "MsSql", nameof(MsSqlConnectionConfiguration.SessionContextApplyTimeoutSeconds), _logger);
        if (applyTimeout.IsFailure)
            return applyTimeout.ToNewResult<IGenericConnection>();

        // The bulk copy's settings (FDW-4959): the connection's own, else the type's declared defaults.
        var bulkCopy = BulkCopySettings(configuration);
        if (bulkCopy.IsFailure)
            return bulkCopy.ToNewResult<IGenericConnection>();

        // Why: ByName returns the NotFound sentinel for an unrecognized type -- never null. An
        // unknown authentication type is a configuration defect, not "no authentication".
        var auth = MsSqlAuthenticationTypes.ByName(configuration.AuthenticationType);
        if (auth.IsEmpty)
            return GenericResult<IGenericConnection>.Failure(
                MsSqlConnectionFactoryLogger.AuthenticationTypeUnknown(
                    _logger, name, configuration.AuthenticationType!));

        MsSqlConnectionFactoryLogger.TraceAuthTypeResolved(_logger, configuration.AuthenticationType!, name);
        MsSqlConnectionFactoryLogger.CreatingConnection(_logger, name);

        // Why normalize: TypeOption lookups are OrdinalIgnoreCase, and seed data drifts in case.
        var normalizedValues = NormalizeAuthValues(configuration.AdditionalProperties);

        // NO FALLBACKS: this method never fetches a secret itself -- that is the implementation
        // provider's job, asynchronously, before it calls here. If the authentication type needs one
        // and none was resolved, building the connection string anyway would silently produce a
        // passwordless connection string rather than the one actually configured.
        var requirement = auth.RequiredSecret(normalizedValues, _logger);
        if (!requirement.IsSuccess)
            return requirement.ToNewResult<IGenericConnection>();
        if (!requirement.Value.IsEmpty && string.IsNullOrEmpty(resolvedSecret))
            return GenericResult<IGenericConnection>.Failure(
                MsSqlConnectionFactoryLogger.SecretManagerRequired(_logger, name, requirement.Value.KeyName));

        var built = BuildConnectionString(configuration, auth, normalizedValues, resolvedSecret, name, connectTimeout.Value, commandTimeout.Value);
        if (!built.IsSuccess)
            return built.ToNewResult<IGenericConnection>();

        return GenericResult<IGenericConnection>.Success(new MsSqlConnection(
            _connectionLogger,
            configuration,
            built.Value.ConnectionString,
            commandTimeout.Value,
            _authenticationContextAccessor)
        {
            TranslationSettings = TranslationSettings.Resolve(configuration.MaxParametersBeforeTempTable, declaredDefault),
            ProbeTimeoutSeconds = probeTimeout.Value,
            SessionContextApplyTimeoutSeconds = applyTimeout.Value,
            BulkCopySettings = bulkCopy.Value!,
            SessionLimits = SessionLimits,
        });
    }



    /// <summary>
    /// Result of building a connection string.
    /// </summary>
    private readonly record struct ConnectionStringResult(string ConnectionString);

    private static Dictionary<string, string?> NormalizeAuthValues(IDictionary<string, string?>? source)
    {
        if (source is Dictionary<string, string?> { Comparer: StringComparer ci } d && ReferenceEquals(ci, StringComparer.OrdinalIgnoreCase))
            return d;
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (source is null) return result;
        foreach (var kv in source) result[kv.Key] = kv.Value;
        return result;
    }

    private IGenericResult<ConnectionStringResult> BuildConnectionString(
        MsSqlConnectionConfiguration configuration,
        MsSqlAuthenticationConfiguration auth,
        IReadOnlyDictionary<string, string?> authValues,
        string? resolvedPassword,
        string connectionName,
        int connectTimeoutSeconds,
        int commandTimeoutSeconds)
    {
        if (auth.IsEmpty)
        {
            return GenericResult<ConnectionStringResult>.Failure(
                MsSqlConnectionFactoryLogger.AuthenticationTypeNotSpecified(_logger, connectionName));
        }

        var validation = auth.Validate(authValues, _logger);
        if (!validation.IsSuccess)
        {
            return validation.ToNewResult<ConnectionStringResult>();
        }

        var identity = MsSqlConnectionString.Identity(configuration, auth, authValues, resolvedPassword, _logger);
        if (!identity.IsSuccess)
        {
            return identity.ToNewResult<ConnectionStringResult>();
        }

        var connectionString = ApplyOptions(identity.Value!, configuration, connectTimeoutSeconds, commandTimeoutSeconds).ConnectionString;
        return GenericResult<ConnectionStringResult>.Success(new ConnectionStringResult(connectionString));
    }

    /// <summary>
    /// Sets the connection's options on the builder that already carries its server, database and authentication.
    /// </summary>
    /// <remarks>
    /// Every value is a typed <see cref="SqlConnectionStringBuilder"/> property, which quotes it. No connection string is made by text.
    /// </remarks>
    private static SqlConnectionStringBuilder ApplyOptions(SqlConnectionStringBuilder builder, MsSqlConnectionConfiguration configuration, int connectTimeoutSeconds, int commandTimeoutSeconds)
    {
        builder.ConnectTimeout = connectTimeoutSeconds;
        // Every command opened on this connection takes the connection's command timeout unless it sets its own (FDW-4904): the schema
        // discoverer's, DataVault's and the record statements' commands set none, and so no longer take the driver's own 30 seconds.
        builder.CommandTimeout = commandTimeoutSeconds;
        builder.Encrypt = configuration.Encrypt;
        builder.TrustServerCertificate = configuration.TrustServerCertificate;
        builder.Pooling = configuration.EnableConnectionPooling;
        builder.MultipleActiveResultSets = configuration.EnableMultipleActiveResultSets;

        // Pool sizes apply to a pooled connection only: one that does not pool states none, and SqlConnectionStringBuilder refuses a
        // MaxPoolSize of 0 even with pooling off.
        if (configuration.EnableConnectionPooling)
        {
            builder.MinPoolSize = configuration.MinPoolSize;
            builder.MaxPoolSize = configuration.MaxPoolSize;
        }

        return builder;
    }

    // A pooled connection's sizes are usable when MaxPoolSize is at least 1 and MinPoolSize is from 0 to MaxPoolSize; a connection that does
    // not pool uses neither.
    private static bool PoolSizesUsable(MsSqlConnectionConfiguration configuration)
        => !configuration.EnableConnectionPooling
           || (configuration.MaxPoolSize >= 1 && configuration.MinPoolSize >= 0 && configuration.MinPoolSize <= configuration.MaxPoolSize);

    // A bulk copy's batch size, timeout and table lock: each the connection's own, else the default its type declared.
    private IGenericResult<MsSqlBulkCopySettings> BulkCopySettings(MsSqlConnectionConfiguration configuration)
    {
        var batchSize = DeclaredSetting.EffectiveCount(configuration.BulkCopyBatchSize, DefaultBulkCopyBatchSize, "MsSql", nameof(MsSqlConnectionConfiguration.BulkCopyBatchSize), _logger);
        if (batchSize.IsFailure)
            return batchSize.ToNewResult<MsSqlBulkCopySettings>();
        var timeout = DeclaredSeconds.Effective(configuration.BulkCopyTimeoutSeconds, DefaultBulkCopyTimeoutSeconds, "MsSql", nameof(MsSqlConnectionConfiguration.BulkCopyTimeoutSeconds), _logger);
        if (timeout.IsFailure)
            return timeout.ToNewResult<MsSqlBulkCopySettings>();
        var tableLock = DeclaredSetting.EffectiveFlag(configuration.BulkCopyTableLock, DefaultBulkCopyTableLock, "MsSql", nameof(MsSqlConnectionConfiguration.BulkCopyTableLock), _logger);
        return tableLock.IsFailure
            ? tableLock.ToNewResult<MsSqlBulkCopySettings>()
            : GenericResult<MsSqlBulkCopySettings>.Success(new MsSqlBulkCopySettings(batchSize.Value, timeout.Value, tableLock.Value));
    }
}
