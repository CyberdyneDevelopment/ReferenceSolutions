using Fdw.ServiceTypes;
using Fdw.Services.Connections.PostgreSql.Authentication;
using Fdw.Services.Connections.Logging;
using System.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections;
using Fdw.Data.Abstractions;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.Results;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.Connections.PostgreSql.Discovery;
using Fdw.Services.Connections.PostgreSql.Logging;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.DataNodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Fdw.Services.Connections.PostgreSql;
using Fdw.Services.Connections.PostgreSql.Validation;
using FdwReferenceConnections.PostgreSql.Discovery;
using Fdw.Services.Connections.Abstractions.Authentication;
using Fdw.Commands.Data.Abstractions.Logging;

namespace FdwReferenceConnections.PostgreSql;

/// <summary>
/// Service type definition for PostgreSQL connections.
/// Provides metadata, factory creation, and schema discovery capabilities for PostgreSQL connections.
/// </summary>
[ExcludeFromCodeCoverage]
[Implementation(typeof(ConnectionTypes), "PostgreSql")]
public sealed class PostgreSqlConnectionType
    : ConnectionTypeBase<IGenericConnection, IPostgreSqlConnectionFactory, PostgreSqlConnectionConfiguration>,
      ISchemaDiscovery<PostgreSqlConnection>,
      ISingleContainerDiscovery,
      ISupportsContainerTypes,
      ISupportsFieldTypes,
      ISupportsWriteModes,
      ISupportsDataPathFormats,
      ISupportsAuthenticationMethods
{
    private ILogger<PostgreSqlConnectionType>? _logger;
    private IPostgreSqlSchemaDiscoverer? _discoverer;

    /// <summary>
    /// Gets the tuning defaults this type carries (FDW-3823, Mike: "the thing you select carries it"), Port 5432, SslMode Prefer, MinPoolSize 0, MaxPoolSize 100, CommandTimeout 30, ConnectionTimeout 15 (FDW-4904): a configuration that states its own
    /// value uses it, and a host can change one at registration with ServiceTypeDefaults.Override. What the caller chooses (where it connects,
    /// which schema, how it authenticates, whether it trusts a certificate) has no default.
    /// </summary>
    public override IReadOnlyDictionary<string, object> DeclaredDefaults
        => _declaredDefaults ??= ServiceTypeDefaults.With(base.DeclaredDefaults, (nameof(PostgreSqlConnectionConfiguration.Port), 5432), (nameof(PostgreSqlConnectionConfiguration.SslMode), "Prefer"), (nameof(PostgreSqlConnectionConfiguration.MinPoolSize), 0), (nameof(PostgreSqlConnectionConfiguration.MaxPoolSize), 100), (nameof(IDatabaseConnectionConfiguration.MaxParametersBeforeTempTable), 50), (nameof(PostgreSqlConnectionConfiguration.CommandTimeout), 30), (nameof(PostgreSqlConnectionConfiguration.ConnectionTimeout), 15));

    private IReadOnlyDictionary<string, object>? _declaredDefaults;

    // The default of MaxParametersBeforeTempTable is declared in DeclaredDefaults (FDW-4267, FDW-3823) and read here through ServiceTypeDefaults, so a host changes it with
    // ServiceTypeDefaults.Override at registration and a connection that states its own number takes that instead. A kind that declares none returns a coded failure from
    // its Register phase, so the host stops with a named reason.
    private IGenericResult<int> ResolveMaxParametersBeforeTempTable(ILoggerFactory loggerFactory)
        => ServiceTypeDefaults.TryResolve(this, nameof(IDatabaseConnectionConfiguration.MaxParametersBeforeTempTable), out var value) && value is int number
            ? GenericResult<int>.Success(number)
            : GenericResult<int>.Failure(DatabaseCommandLog.MaxParametersBeforeTempTableNotDeclared(loggerFactory.CreateLogger<PostgreSqlConnectionType>(), Name));

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgreSqlConnectionType"/> class.
    /// </summary>
    public PostgreSqlConnectionType() : base(
        name: "PostgreSql",
        sectionName: "PostgreSql",
        displayName: "PostgreSQL",
        description: "PostgreSQL database connection",
        category: "Database",
        defaultContainerName: "PostgreSqlConnectionConfiguration")
    {
        // Endpoint behavior: the flat request's Server is this type's Host and its Authentication is
        // AdditionalProperties; which of those are secret is the authentication type's to say; what a connection
        // must state (where it connects, its timeouts, MaxSerialInsert, its pool) is the configuration validator's,
        // and the values its authentication type requires are checked by CheckConfiguration.
        EndpointAlias("server", nameof(PostgreSqlConnectionConfiguration.Host));
        EndpointAlias("authentication", nameof(PostgreSqlConnectionConfiguration.AdditionalProperties));
        EndpointValidation(new PostgreSqlConnectionConfigurationValidator());
        EndpointValidation(CheckConfiguration);

        // Why Initialize: this wiring needs a LIVE container, and Register runs while the
        // container is still being built.
        Initialization((host, hostLoggerFactory) =>
        {
            var services = host.Services;
            var loggerFactory = services.GetService<ILoggerFactory>();
            _logger = loggerFactory?.CreateLogger<PostgreSqlConnectionType>() ?? NullLogger<PostgreSqlConnectionType>.Instance;

            // Why: Typed body providers are registered with the header provider (ConnectionConfigurationProvider)
            // via discriminator dispatch. PostgreSqlConnectionConfiguration no longer inherits
            // IConnectionImplementationConfiguration — it implements IConnectionImplementationConfiguration directly.
            services.GetRequiredService<IConnectionConfigurationProvider>().Register(Name, services.GetRequiredService<IPostgreSqlConnectionConfigurationProvider>());

            // The configuration provider above tells the domain how to READ this option's rows; this
            // hands the runtime connection provider what it BUILDS a connection with. Without it
            // IConnectionProvider's registry stays empty and every connection of this kind fails with
            // "no factory for service option" -- which is how the credential vault lost AuthDb.
            var implementationRegistered = services.GetRequiredService<IConnectionProvider>()
                .Register(Name, () => services.GetRequiredService<IPostgreSqlConnectionProvider>());
            if (!implementationRegistered.IsSuccess) return implementationRegistered.ToNewResult<IHost>();

            PostgreSqlConnectionLog.ConnectionCreated(_logger, "PostgreSqlConnectionType", "provider", 0, "registered");

            // Store IPostgreSqlSchemaDiscoverer directly — avoids circular dependency.
            // IPostgreSqlSchemaDiscoverer (PostgreSqlSchemaDiscoverer) only depends on ILogger — no cycle.
            _discoverer = services.GetService<IPostgreSqlSchemaDiscoverer>();

    
            return GenericResult<IHost>.Success(host);
        });

        Configuration(builder =>
        {

    
            return GenericResult<IHostApplicationBuilder>.Success(builder);
        });

        // Why Append and not Registration: Registration REPLACES the phase body, and
        // ConnectionTypeBase's constructor has already prepended this option's factory registration
        // onto it. Replacing therefore silently discards the base's contribution — which is exactly
        // how every connection kind stopped being creatable while each option's own wiring kept
        // working and logging success. Appending composes onto what the base put there.
        Registration((builder, loggerFactory) =>
        {
            var maxParameters = ResolveMaxParametersBeforeTempTable(loggerFactory ?? NullLoggerFactory.Instance);
            if (maxParameters.IsFailure) return maxParameters.ToNewResult<IHostApplicationBuilder>();

            // The timeouts (FDW-4904) are read once, here, where a host has had its chance to change them, and the factory takes the values.
            var registrationLogger = (loggerFactory ?? NullLoggerFactory.Instance).CreateLogger<PostgreSqlConnectionType>();
            var commandTimeout = DeclaredSeconds.Resolve(this, nameof(PostgreSqlConnectionConfiguration.CommandTimeout), registrationLogger);
            if (commandTimeout.IsFailure) return commandTimeout.ToNewResult<IHostApplicationBuilder>();
            var connectTimeout = DeclaredSeconds.Resolve(this, nameof(PostgreSqlConnectionConfiguration.ConnectionTimeout), registrationLogger);
            if (connectTimeout.IsFailure) return connectTimeout.ToNewResult<IHostApplicationBuilder>();

            // Why: this option registers its factory WITH WHAT THAT FACTORY NEEDS, exactly as
            // HttpConnectionType registers AddHttpClient() for its own factory. PostgreSQL supports
            // password authentication, whose value is read from a named secret manager.
            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(IPostgreSqlConnectionFactory),
                sp => new PostgreSqlConnectionFactory(
                sp.GetRequiredService<ILogger<PostgreSqlConnectionFactory>>(),
                sp.GetRequiredService<ILogger<PostgreSqlConnection>>())
                {
                    DefaultMaxParametersBeforeTempTable = maxParameters.Value,
                    DefaultCommandTimeoutSeconds = commandTimeout.Value,
                    DefaultConnectionTimeoutSeconds = connectTimeout.Value,
                },
                ServiceLifetime.Singleton));
            // Why: the provider looks up the secret manager a stored reference names in the platform's scope, which is set on this accessor (FDW-9246).
            builder.Services.TryAddSingleton<IAuthenticationContextAccessor, AuthenticationContextAccessor>();
            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(IPostgreSqlConnectionProvider),
                sp => new PostgreSqlConnectionProvider(
                    sp.GetRequiredService<IPostgreSqlConnectionFactory>(),
                    sp.GetRequiredService<ISecretManagerProvider>(),
                    sp.GetRequiredService<IAuthenticationContextAccessor>(),
                    sp.GetService<ILogger<PostgreSqlConnectionProvider>>()),
                ServiceLifetime.Singleton));
            builder.Services.AddSingleton<IPostgreSqlConnectionConfigurationProvider, PostgreSqlConnectionConfigurationProvider>(sp => new PostgreSqlConnectionConfigurationProvider(
                sp.GetRequiredService<ILoggerFactory>().CreateLogger<PostgreSqlConnectionConfigurationProvider>(),
                sp.GetRequiredService<IConfigurationGatewayProvider>(),
                ConnectionTypes.ConfigurationConnection, PathName, Container));

            // Why here: DiscoverSchema() on this type resolves the discoverer, so this type registers it.
            builder.Services.AddSingleton<IPostgreSqlSchemaDiscoverer, PostgreSqlSchemaDiscoverer>();

            return GenericResult<IHostApplicationBuilder>.Success(builder);

        });

    }




    // ── SupportedCommands ─────────────────────────────────────────────────────

    /// <summary>
    /// PostgreSQL lists the compound (pushed-down JOIN) read mode and the unit of work. The data commands it runs natively are the
    /// ones its translator collection holds; the rest compose from those.
    /// </summary>
    // Why: ByName() returns the TypeCollection singleton — never instantiate capabilities inline.
    public override IReadOnlyList<ICommandCapabilityType> SupportedCommands =>
    [
        CommandCapabilityTypes.ByName("CompoundQuery"),
        CommandCapabilityTypes.ByName("UnitOfWork"),
    ];

    // ── SupportedDiscoveryTypes ────────────────────────────────────────────────

    /// <summary>
    /// PostgreSQL discovers its schema from its catalog (information_schema); a connection of this kind may also
    /// decline with <c>None</c>.
    /// </summary>
    public override IReadOnlyList<ISchemaDiscoveryType> SupportedDiscoveryTypes =>
        [SchemaDiscoveryTypes.ByName("PostgreSql"), SchemaDiscoveryTypes.None];

    // ── ISupportsAuthenticationMethods ─────────────────────────────────────────

    /// <inheritdoc/>
    /// <remarks>Read from the PostgreSqlAuthenticationTypes options' own declarations each time, never cached at construction.</remarks>
    public IReadOnlyList<ConnectionAuthenticationMethod> AuthenticationMethods
        => PostgreSqlAuthenticationTypes.All().Select(method => ConnectionAuthenticationMethod.Of(method)).ToList();

    // ── ISupportsContainerTypes ────────────────────────────────────────────────

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedContainerTypes =>
        ["Table", "View", "Function"];

    // ── ISupportsFieldTypes ────────────────────────────────────────────────────

    /// <inheritdoc />
    public IReadOnlyList<FieldTypeInfo> SupportedFieldTypes =>
    [
        new("text",        "text",            "Text"),
        new("varchar",     "character varying", "Variable-Length Text (varchar)"),
        new("integer",     "integer",         "Integer (32-bit)"),
        new("bigint",      "bigint",          "Integer (64-bit)"),
        new("numeric",     "numeric(18,4)",   "Decimal (numeric)"),
        new("timestamp",   "timestamp",       "Date/Time (timestamp)"),
        new("boolean",     "boolean",         "Boolean"),
        new("uuid",        "uuid",            "GUID (uuid)"),
        new("bytea",       "bytea",           "Binary (bytea)"),
    ];

    // ── ISupportsWriteModes ────────────────────────────────────────────────────

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedWriteModes =>
        ["Append", "Overwrite", "Upsert"];

    // ── ISupportsDataPathFormats ───────────────────────────────────────────────

    /// <inheritdoc />
    public IReadOnlyList<string> SupportedPathFormats =>
        ["{schema}.{table}", "{schema}.{function}"];

    // ── ISchemaDiscovery<PostgreSqlConnection> ──────────────────────────────────

    /// <summary>
    /// Discovers the schema of a PostgreSQL database using the provided typed connection.
    /// </summary>
    /// <param name="connection">The open connection to discover through.</param>
    /// <param name="discoveryType">The connection's chosen option; this kind has one strategy, its catalog.</param>
    /// <param name="options">Which schemas and object kinds to include.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<IGenericResult<IReadOnlyList<IStorageContainer>>> DiscoverSchema(
        PostgreSqlConnection connection,
        ISchemaDiscoveryType discoveryType,
        DataStoreDiscoveryOptions options,
        CancellationToken cancellationToken)
    {
        var logger = _logger ?? NullLogger<PostgreSqlConnectionType>.Instance;
        if (_discoverer == null)
            return GenericResult<IReadOnlyList<IStorageContainer>>.Failure(
                PostgreSqlSchemaDiscoveryLog.SchemaDiscovererNotRegistered(logger));

        if (connection == null)
            return GenericResult<IReadOnlyList<IStorageContainer>>.Failure(
                PostgreSqlSchemaDiscoveryLog.DataStoreNull(logger));

        var pgOptions = new Fdw.Services.Connections.PostgreSql.Discovery.SchemaDiscoveryOptions
        {
            ExcludedSchemas = options.ExcludedSchemas,
            IncludeOnlySchemas = options.IncludeOnlySchemas,
            DiscoverViews = options.DiscoverViews,
            DiscoverIndexes = options.DiscoverIndexes,
            DiscoverForeignKeys = options.DiscoverForeignKeys,
            DiscoverDescriptions = options.DiscoverDescriptions,
        };

        var discoverResult = await _discoverer.DiscoverSchema(connection, pgOptions, cancellationToken).ConfigureAwait(false);
        if (!discoverResult.IsSuccess || discoverResult.Value == null)
            return discoverResult.ToNewResult<IReadOnlyList<IStorageContainer>>();

        var specs = new List<DiscoveredContainerSpec>();
        foreach (var path in discoverResult.Value.Paths)
        {
            foreach (var discovered in path.Containers)
            {
                var spec = PostgreSqlDiscoveredSpecs.ToSpec(logger, path.SchemaName, discovered);
                if (spec.IsFailure || spec.Value is not { } described)
                    return spec.ToNewResult<IReadOnlyList<IStorageContainer>>();

                specs.Add(described);
            }
        }

        // Each container carries the keys the catalog declares on it; a foreign key whose target was not read comes back as a coded
        // warning on the success (FDW-6309).
        var assembled = DiscoveredContainers.AsStorageContainers(DiscoveredContainers.Assemble(
            specs,
            new DiscoveredKeyMessages(
                (key, schema, table, referencedSchema, referencedTable) =>
                    PostgreSqlSchemaDiscoveryLog.ForeignKeyTargetNotDiscovered(logger, key, schema, table, referencedSchema, referencedTable),
                (key, schema, table, column) => PostgreSqlSchemaDiscoveryLog.KeyColumnNotFound(logger, key, schema, table, column))));
        if (assembled.IsFailure || assembled.Value is not { } containers)
            return assembled;

        PostgreSqlSchemaDiscoveryLog.ContainersRegisteredFromDiscovery(logger, containers.Count, connection.Name);
        return DiscoveredContainers.WithWarnings(assembled, discoverResult.Messages);
    }

    // ── ISingleContainerDiscovery ──────────────────────────────────────────────

    /// <summary>
    /// Reads one table or view of the PostgreSQL store from its catalog (FDW-7988): what a pipeline run uses for a table that is not a recorded container.
    /// </summary>
    /// <param name="connection">The open connection to read through.</param>
    /// <param name="discoveryType">The connection's chosen option; this kind has one strategy, its catalog.</param>
    /// <param name="pathValue">The schema the table is in.</param>
    /// <param name="containerName">The table or view.</param>
    /// <param name="cancellationToken">Cancellation token; a cancel is passed up as a cancel.</param>
    /// <returns>The table with its fields and primary key; a success that holds nothing when the login sees no such table; a failure when the read failed.</returns>
    public async Task<IGenericResult<IStorageContainer?>> DiscoverContainer(
        IGenericConnection connection,
        ISchemaDiscoveryType discoveryType,
        string pathValue,
        string containerName,
        CancellationToken cancellationToken)
    {
        var logger = _logger ?? NullLogger<PostgreSqlConnectionType>.Instance;
        if (_discoverer == null)
            return GenericResult<IStorageContainer?>.Failure(PostgreSqlSchemaDiscoveryLog.SchemaDiscovererNotRegistered(logger));

        if (connection is not PostgreSqlConnection typed)
            return GenericResult<IStorageContainer?>.Failure(PostgreSqlSchemaDiscoveryLog.ConnectionTypeMismatch(logger));

        var read = await _discoverer.DiscoverContainer(typed, pathValue, containerName, cancellationToken).ConfigureAwait(false);
        if (read.IsFailure || read.Value is not { } discovered)
            return read.ToNewResult<IStorageContainer?>();

        var described = PostgreSqlDiscoveredSpecs.ToSpec(logger, pathValue, discovered);
        if (described.IsFailure || described.Value is not { } table)
            return described.ToNewResult<IStorageContainer?>();

        var assembled = DiscoveredContainers.AsStorageContainers(DiscoveredContainers.Assemble(
            [table],
            new DiscoveredKeyMessages(
                (key, schema, name, referencedSchema, referencedTable) =>
                    PostgreSqlSchemaDiscoveryLog.ForeignKeyTargetNotDiscovered(logger, key, schema, name, referencedSchema, referencedTable),
                (key, schema, name, column) => PostgreSqlSchemaDiscoveryLog.KeyColumnNotFound(logger, key, schema, name, column))));
        if (assembled.IsFailure || assembled.Value is not { } containers)
            return assembled.ToNewResult<IStorageContainer?>();

        return containers.Count == 1
            ? GenericResult<IStorageContainer?>.Success(containers[0])
            : GenericResult<IStorageContainer?>.Failure(PostgreSqlSchemaDiscoveryLog.ContainerDiscoveryFailed(
                logger, pathValue, containerName, $"the catalog read gave {containers.Count} containers for one table"));
    }

    /// <summary>
    /// Non-generic ISchemaDiscovery implementation — casts and delegates to the typed overload.
    /// </summary>
    /// <param name="connection">The open connection to discover through.</param>
    /// <param name="discoveryType">The connection's chosen option.</param>
    /// <param name="options">Which schemas and object kinds to include.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public Task<IGenericResult<IReadOnlyList<IStorageContainer>>> DiscoverSchema(
        IGenericConnection connection,
        ISchemaDiscoveryType discoveryType,
        DataStoreDiscoveryOptions options,
        CancellationToken cancellationToken)
    {
        var logger = _logger ?? NullLogger<PostgreSqlConnectionType>.Instance;
        if (connection is not PostgreSqlConnection pgConnection)
            return Task.FromResult(GenericResult<IReadOnlyList<IStorageContainer>>.Failure(
                PostgreSqlSchemaDiscoveryLog.ConnectionTypeMismatch(logger)));

        return DiscoverSchema(pgConnection, discoveryType, options, cancellationToken);
    }

    // What a PostgreSql connection must name before it is saved, beyond what its configuration validator states:
    // every value its authentication type requires. The authentication type's own RequiredProperties say which
    // those are, so a new authentication type needs no rule here. The values naming its stored credentials are the
    // server's to set, after the save stores them (FDW-1086), so they are not asked of the caller here.
    private static IGenericResult CheckConfiguration(PostgreSqlConnectionConfiguration configuration, ILogger logger)
    {
        var problems = new List<string>();
        var authentication = PostgreSqlAuthenticationTypes.ByName(configuration.AuthenticationType);
        if (authentication.IsEmpty)
        {
            problems.Add($"authentication type '{configuration.AuthenticationType}' is not one of: {string.Join(", ", PostgreSqlAuthenticationTypes.All().Select(type => type.Name))}");
        }
        else
        {
            problems.AddRange(authentication.RequiredProperties
                .Where(property => !authentication.IsServerSet(property))
                .Where(property => !configuration.AdditionalProperties.TryGetValue(property, out var value) || string.IsNullOrEmpty(value))
                .Select(property => $"{property} is required for {authentication.Name} authentication"));
        }

        // A name the method reads (a user name, a client id) that is not plain text is refused here, before anything is built or opened; the
        // refusal names the property, never its value.
        return problems.Count == 0
            ? authentication.ValidateNames(new System.Collections.Generic.Dictionary<string, string?>(configuration.AdditionalProperties, System.StringComparer.OrdinalIgnoreCase), logger)
            : GenericResult.Failure(ConnectionEndpointBehaviorLog.ConfigurationRejected(logger, "PostgreSql", string.Join("; ", problems)));
    }

    /// <inheritdoc/>
    protected override ConnectionAuthentication<PostgreSqlConnectionConfiguration> EndpointAuthenticationDeclaration
        => ConnectionAuthentication<PostgreSqlConnectionConfiguration>.Of(nameof(PostgreSqlConnectionConfiguration.AdditionalProperties), configuration => PostgreSqlAuthenticationTypes.ByName(configuration.AuthenticationType));

    /// <inheritdoc/>
    /// <remarks>Builds the kind's own provider, which reads a connection's secret from the managers it is handed (FDW-6360). At start-up those are the ones the schema declares; the factory it is given was registered without a secret-manager provider, so nothing here reads the configuration store.</remarks>
    protected override Fdw.Results.IGenericResult<Fdw.Services.Abstractions.IImplementationServiceProvider<Fdw.Services.Connections.Abstractions.IGenericConnection, Fdw.Services.Connections.Abstractions.IConnectionImplementationConfiguration>> BuildImplementationProvider(
        IPostgreSqlConnectionFactory factory, Fdw.Services.SecretManagers.Abstractions.ISecretManagerProvider secretManagers, Microsoft.Extensions.Logging.ILoggerFactory? loggerFactory)
        => Fdw.Results.GenericResult<Fdw.Services.Abstractions.IImplementationServiceProvider<Fdw.Services.Connections.Abstractions.IGenericConnection, Fdw.Services.Connections.Abstractions.IConnectionImplementationConfiguration>>.Success(
            new PostgreSqlConnectionProvider(factory, secretManagers, new AuthenticationContextAccessor(), loggerFactory?.CreateLogger<PostgreSqlConnectionProvider>()));

    /// <inheritdoc/>
    /// <remarks>
    /// Asked of the authentication method the connection names, which states its own answer
    /// (<c>ConnectionAuthenticationTypeBase.UsesHostIdentity</c>). A method this kind does not know cannot be
    /// answered for, so it is refused rather than read as "no".
    /// </remarks>
    protected override IGenericResult<bool> DecideHostIdentity(PostgreSqlConnectionConfiguration configuration, ILogger logger)
    {
        if (string.IsNullOrEmpty(configuration.AuthenticationType))
        {
            return GenericResult<bool>.Failure(
                ConnectionsResultCodes.ByName("HostIdentityUndetermined"),
                logger,
                ResultDetails.Create("name", configuration.Name, "reason", "it names no authentication method"));
        }

        var authentication = PostgreSqlAuthenticationTypes.ByName(configuration.AuthenticationType);
        if (authentication.IsEmpty)
        {
            return GenericResult<bool>.Failure(
                ConnectionsResultCodes.ByName("HostIdentityUndetermined"),
                logger,
                ResultDetails.Create(
                    "name", configuration.Name,
                    "reason", $"authentication method '{configuration.AuthenticationType}' is not a PostgreSql authentication method"));
        }

        // The method's own answer is not the whole answer: the string the connection would be opened with is built and read too, so a connection whose
        // string signs in as the host is a host-identity connection whatever its method says. Nothing is opened here; no secret is read.
        var values = new System.Collections.Generic.Dictionary<string, string?>(configuration.AdditionalProperties, System.StringComparer.OrdinalIgnoreCase);
        var identity = FdwReferenceConnections.PostgreSql.PostgreSqlConnectionString.Identity(configuration, authentication, values, null, logger);
        return identity.IsSuccess
            ? GenericResult<bool>.Success(authentication.UsesHostIdentity(values) || FdwReferenceConnections.PostgreSql.PostgreSqlConnectionString.ActsAsHost(identity.Value!))
            : identity.ToNewResult<bool>();
    }

    /// <inheritdoc/>
    /// <remarks>This kind calls no address that the platform administrator's list of allowed addresses governs: it opens what its configuration states (a server, a file, a path), not an http or https address.</remarks>
    protected override IGenericResult<System.Collections.Generic.IReadOnlyList<System.Uri>> DecideAddressesCalled(PostgreSqlConnectionConfiguration configuration, ILogger logger)
        => GenericResult<System.Collections.Generic.IReadOnlyList<System.Uri>>.Success([]);

    /// <inheritdoc/>
    /// <remarks>
    /// Asked of the authentication method the connection names: its credential fields, read against the connection's
    /// authentication values. Names only; a credential's value is never read here (FDW-1086).
    /// </remarks>
    protected override IGenericResult<ConnectionCredentialSlots> DescribeCredentials(PostgreSqlConnectionConfiguration configuration, ILogger logger)
    {
        var credentials = CredentialsOf(configuration, logger);
        return credentials.IsFailure
            ? credentials.ToNewResult<ConnectionCredentialSlots>()
            : GenericResult<ConnectionCredentialSlots>.Success(
                ConnectionCredentialSlots.From(credentials.Value.Method, credentials.Value.Credentials, configuration.AdditionalProperties));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A connection that names no authentication method reads no secret, so it answers <see langword="false"/> and is not asked for its
    /// credential slots at start-up (FDW-6387); <see cref="DescribeCredentials"/> still refuses it where connections are saved and read.
    /// A method this kind does not know is refused, as there. Otherwise the answer is whether the method has a secret credential.
    /// </remarks>
    protected override IGenericResult<bool> DecideReadsStoredSecret(PostgreSqlConnectionConfiguration configuration, ILogger logger)
    {
        if (string.IsNullOrEmpty(configuration.AuthenticationType))
            return GenericResult<bool>.Success(false);

        var credentials = CredentialsOf(configuration, logger);
        return credentials.IsFailure
            ? credentials.ToNewResult<bool>()
            : GenericResult<bool>.Success(credentials.Value.Credentials.Any(credential => credential.Secret));
    }

    /// <inheritdoc/>
    /// <remarks>Refuses a field the connection's authentication method does not use rather than storing a reference nothing reads.</remarks>
    protected override IGenericResult BindCredentialReferences(
        PostgreSqlConnectionConfiguration configuration,
        string secretManagerName,
        IReadOnlyDictionary<string, string> secretKeyByField, ILogger logger)
    {
        var credentials = CredentialsOf(configuration, logger);
        if (credentials.IsFailure)
            return credentials;

        var unused = secretKeyByField.Keys
            .Where(field => !credentials.Value.Credentials.Any(credential => string.Equals(credential.Field, field, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (unused.Count > 0)
        {
            return GenericResult.Failure(
                ConnectionsResultCodes.ByName("CredentialsUndetermined"),
                logger,
                ResultDetails.Create(
                    "name", configuration.Name,
                    "reason", $"authentication method '{configuration.AuthenticationType}' uses no credential named {string.Join(", ", unused)}"));
        }

        ConnectionCredentialSlots.Bind(configuration.AdditionalProperties, secretManagerName, secretKeyByField);
        return GenericResult.Success();
    }

    // The authentication method the connection names and its credentials; a connection that names none, or
    // one this kind does not know, cannot say which credentials it uses. The method travels with the credentials so a
    // caller never reads the configuration's AuthenticationType again after this has checked it.
    private static IGenericResult<(string Method, IReadOnlyList<ConnectionCredentialField> Credentials)> CredentialsOf(PostgreSqlConnectionConfiguration configuration, ILogger logger)
    {
        if (string.IsNullOrEmpty(configuration.AuthenticationType))
        {
            return GenericResult<(string Method, IReadOnlyList<ConnectionCredentialField> Credentials)>.Failure(
                ConnectionsResultCodes.ByName("CredentialsUndetermined"),
                logger,
                ResultDetails.Create("name", configuration.Name, "reason", "it names no authentication method"));
        }

        var authentication = PostgreSqlAuthenticationTypes.ByName(configuration.AuthenticationType);
        if (authentication.IsEmpty)
        {
            return GenericResult<(string Method, IReadOnlyList<ConnectionCredentialField> Credentials)>.Failure(
                ConnectionsResultCodes.ByName("CredentialsUndetermined"),
                logger,
                ResultDetails.Create(
                    "name", configuration.Name,
                    "reason", $"authentication method '{configuration.AuthenticationType}' is not a PostgreSql authentication method"));
        }

        return GenericResult<(string Method, IReadOnlyList<ConnectionCredentialField> Credentials)>.Success((configuration.AuthenticationType, authentication.Credentials));
    }
}
