using Fdw.ServiceTypes;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.Sqlite.Authentication;
using Fdw.Services.Connections.Results;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.Data.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Fdw.Services.Connections.Sqlite;
using Fdw.Services.Connections.Sqlite.Validation;
using Fdw.Services.Connections.Abstractions.Authentication;
using System.Linq;
using System;
using Fdw.Commands.Data.Abstractions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Sqlite;

/// <summary>
/// Service type definition for SQLite connections.
/// </summary>
[ExcludeFromCodeCoverage]
[Implementation(typeof(ConnectionTypes), "Sqlite")]
public sealed class SqliteConnectionType
    : ConnectionTypeBase<IGenericConnection, ISqliteConnectionFactory, SqliteConnectionConfiguration>,
      ISupportsContainerTypes,
      ISupportsFieldTypes,
      ISupportsWriteModes,
      ISupportsAuthenticationMethods
{

    /// <summary>
    /// Gets the tuning defaults this type carries (FDW-3823, Mike: "the thing you select carries it"), Mode ReadWriteCreate, Cache Default, ForeignKeys false, DefaultTimeout 30 (FDW-4904): a configuration that states its own
    /// value uses it, and a host can change one at registration with ServiceTypeDefaults.Override. What the caller chooses (where it connects,
    /// which schema, how it authenticates, whether it trusts a certificate) has no default.
    /// </summary>
    public override IReadOnlyDictionary<string, object> DeclaredDefaults
        => _declaredDefaults ??= ServiceTypeDefaults.With(base.DeclaredDefaults, (nameof(SqliteConnectionConfiguration.Mode), "ReadWriteCreate"), (nameof(SqliteConnectionConfiguration.Cache), "Default"), (nameof(SqliteConnectionConfiguration.ForeignKeys), false), (nameof(IDatabaseConnectionConfiguration.MaxParametersBeforeTempTable), 50), (nameof(SqliteConnectionConfiguration.DefaultTimeout), 30));

    private IReadOnlyDictionary<string, object>? _declaredDefaults;

    // The default of MaxParametersBeforeTempTable is declared in DeclaredDefaults (FDW-4267, FDW-3823) and read here through ServiceTypeDefaults, so a host changes it with
    // ServiceTypeDefaults.Override at registration and a connection that states its own number takes that instead. A kind that declares none returns a coded failure from
    // its Register phase, so the host stops with a named reason.
    private IGenericResult<int> ResolveMaxParametersBeforeTempTable(ILoggerFactory loggerFactory)
        => ServiceTypeDefaults.TryResolve(this, nameof(IDatabaseConnectionConfiguration.MaxParametersBeforeTempTable), out var value) && value is int number
            ? GenericResult<int>.Success(number)
            : GenericResult<int>.Failure(DatabaseCommandLog.MaxParametersBeforeTempTableNotDeclared(loggerFactory.CreateLogger<SqliteConnectionType>(), Name));

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteConnectionType"/> class.
    /// </summary>
    public SqliteConnectionType() : base(
        name: "Sqlite",
        sectionName: "Sqlite",
        displayName: "SQLite",
        description: "SQLite embedded database connection",
        category: "Database",
        defaultContainerName: "SqliteConnectionConfiguration")
    {
        // What a SQLite connection must state (where its data is, its mode and cache, a positive timeout) is the configuration
        // validator's; a create or update that fails it is refused before it is saved (FDW-3541).
        EndpointValidation(new SqliteConnectionConfigurationValidator());

        // Why Initialize: this wiring needs a LIVE container, and Register runs while the
        // container is still being built.
        Initialization((host, loggerFactory) =>
        {
            var services = host.Services;
            services.GetRequiredService<IConnectionConfigurationProvider>().Register(Name, services.GetRequiredService<ISqliteConnectionConfigurationProvider>());

            // The configuration provider above tells the domain how to READ this option's rows; this
            // hands the runtime connection provider what it BUILDS a connection with. Without it
            // IConnectionProvider's registry stays empty and every connection of this kind fails with
            // "no factory for service option" -- which is how the credential vault lost AuthDb.
            var implementationRegistered = services.GetRequiredService<IConnectionProvider>()
                .Register(Name, () => services.GetRequiredService<ISqliteConnectionProvider>());
            if (!implementationRegistered.IsSuccess) return implementationRegistered.ToNewResult<IHost>();

            // without re-resolving from DI each call.
    
            return GenericResult<IHost>.Success(host);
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

            // The command timeout (FDW-4904) is read once, here, where a host has had its chance to change it, and the factory takes the value.
            var commandTimeout = DeclaredSeconds.Resolve(this, nameof(SqliteConnectionConfiguration.DefaultTimeout), (loggerFactory ?? NullLoggerFactory.Instance).CreateLogger<SqliteConnectionType>());
            if (commandTimeout.IsFailure) return commandTimeout.ToNewResult<IHostApplicationBuilder>();

            // Why: this option registers its factory WITH WHAT THAT FACTORY NEEDS, exactly as
            // HttpConnectionType registers AddHttpClient() for its own factory. SQLite supports
            // EncryptionKey authentication, which resolves its key from a named secret manager.
            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(ISqliteConnectionFactory),
                sp => new SqliteConnectionFactory(
                sp.GetRequiredService<ILogger<SqliteConnectionFactory>>(),
                sp.GetRequiredService<ILogger<SqliteConnection>>())
                {
                    DefaultMaxParametersBeforeTempTable = maxParameters.Value,
                    DefaultCommandTimeoutSeconds = commandTimeout.Value,
                },
                ServiceLifetime.Singleton));
            // Why: the provider looks up the secret manager a stored reference names in the platform's scope, which is set on this accessor (FDW-9246).
            builder.Services.TryAddSingleton<IAuthenticationContextAccessor, AuthenticationContextAccessor>();
            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(ISqliteConnectionProvider),
                sp => new SqliteConnectionProvider(
                    sp.GetRequiredService<ISqliteConnectionFactory>(),
                    sp.GetRequiredService<ISecretManagerProvider>(),
                    sp.GetRequiredService<IAuthenticationContextAccessor>(),
                    sp.GetService<ILogger<SqliteConnectionProvider>>()),
                ServiceLifetime.Singleton));
            builder.Services.AddSingleton<ISqliteConnectionConfigurationProvider, SqliteConnectionConfigurationProvider>(sp => new SqliteConnectionConfigurationProvider(
                sp.GetRequiredService<ILoggerFactory>().CreateLogger<SqliteConnectionConfigurationProvider>(),
                sp.GetRequiredService<IConfigurationGatewayProvider>(),
                ConnectionTypes.ConfigurationConnection, PathName, Container));
            return GenericResult<IHostApplicationBuilder>.Success(builder);
    
        });

    }

    // Why (no Configure override): connection configuration lives in PlatformConfiguration and is read
    // through the domain provider, so there is nothing to bind from appsettings. The Configure
    // phase still runs — ServiceTypeBase supplies the no-op.



    // ── IConnectionType — metadata ─────────────────────────────────────────────

    /// <summary>
    /// SQLite lists the compound (JOIN) read mode. The data commands it runs natively are the ones its
    /// translator collection holds; the rest compose from those. No bulk copy (no SqlBulkCopy equivalent).
    /// </summary>
    public override IReadOnlyList<ICommandCapabilityType> SupportedCommands =>
    [
        CommandCapabilityTypes.ByName("CompoundQuery"),
        CommandCapabilityTypes.ByName("UnitOfWork"),
    ];

    // ── ISupportsAuthenticationMethods ─────────────────────────────────────────

    /// <inheritdoc/>
    /// <remarks>Read from the SqliteAuthenticationTypes options' own declarations each time, never cached at construction.</remarks>
    public IReadOnlyList<ConnectionAuthenticationMethod> AuthenticationMethods
        => SqliteAuthenticationTypes.All().Select(method => ConnectionAuthenticationMethod.Of(method)).ToList();

    // ── ISupportsContainerTypes ────────────────────────────────────────────────

    /// <inheritdoc/>
    public IReadOnlyList<string> SupportedContainerTypes => ["Table", "View"];

    // ── ISupportsFieldTypes ────────────────────────────────────────────────────

    /// <inheritdoc/>
    // Why: SQLite uses dynamic typing; these are the SQLite affinity names plus common aliases.
    public IReadOnlyList<FieldTypeInfo> SupportedFieldTypes =>
    [
        new("TEXT",    "TEXT",            "Text"),
        new("INTEGER", "INTEGER",         "Integer"),
        new("REAL",    "REAL",            "Real (floating point)"),
        new("NUMERIC", "NUMERIC",         "Numeric (decimal)"),
        new("BLOB",    "BLOB",            "Binary"),
    ];

    // ── ISupportsWriteModes ────────────────────────────────────────────────────

    /// <inheritdoc/>
    public IReadOnlyList<string> SupportedWriteModes => ["Append", "TruncateInsert"];

    /// <inheritdoc/>
    protected override ConnectionAuthentication<SqliteConnectionConfiguration> EndpointAuthenticationDeclaration
        => ConnectionAuthentication<SqliteConnectionConfiguration>.Of(nameof(SqliteConnectionConfiguration.AdditionalProperties), configuration => SqliteAuthenticationTypes.ByName(configuration.AuthenticationType));

    /// <inheritdoc/>
    /// <remarks>Builds the kind's own provider, which reads a connection's secret from the managers it is handed (FDW-6360). At start-up those are the ones the schema declares; the factory it is given was registered without a secret-manager provider, so nothing here reads the configuration store.</remarks>
    protected override Fdw.Results.IGenericResult<Fdw.Services.Abstractions.IImplementationServiceProvider<Fdw.Services.Connections.Abstractions.IGenericConnection, Fdw.Services.Connections.Abstractions.IConnectionImplementationConfiguration>> BuildImplementationProvider(
        ISqliteConnectionFactory factory, Fdw.Services.SecretManagers.Abstractions.ISecretManagerProvider secretManagers, Microsoft.Extensions.Logging.ILoggerFactory? loggerFactory)
        => Fdw.Results.GenericResult<Fdw.Services.Abstractions.IImplementationServiceProvider<Fdw.Services.Connections.Abstractions.IGenericConnection, Fdw.Services.Connections.Abstractions.IConnectionImplementationConfiguration>>.Success(
            new SqliteConnectionProvider(factory, secretManagers, new AuthenticationContextAccessor(), loggerFactory?.CreateLogger<SqliteConnectionProvider>()));

    /// <inheritdoc/>
    /// <remarks>
    /// Asked of the authentication method the connection names, which states its own answer
    /// (<c>ConnectionAuthenticationTypeBase.UsesHostIdentity</c>). A method this kind does not know cannot be
    /// answered for, so it is refused rather than read as "no".
    /// </remarks>
    protected override IGenericResult<bool> DecideHostIdentity(SqliteConnectionConfiguration configuration, ILogger logger)
    {
        if (string.IsNullOrEmpty(configuration.AuthenticationType))
        {
            return GenericResult<bool>.Failure(
                ConnectionsResultCodes.ByName("HostIdentityUndetermined"),
                logger,
                ResultDetails.Create("name", configuration.Name, "reason", "it names no authentication method"));
        }

        var authentication = SqliteAuthenticationTypes.ByName(configuration.AuthenticationType);
        if (authentication.IsEmpty)
        {
            return GenericResult<bool>.Failure(
                ConnectionsResultCodes.ByName("HostIdentityUndetermined"),
                logger,
                ResultDetails.Create(
                    "name", configuration.Name,
                    "reason", $"authentication method '{configuration.AuthenticationType}' is not a Sqlite authentication method"));
        }

        return GenericResult<bool>.Success(authentication.UsesHostIdentity(
            new System.Collections.Generic.Dictionary<string, string?>(configuration.AdditionalProperties, System.StringComparer.OrdinalIgnoreCase)));
    }

    /// <inheritdoc/>
    /// <remarks>This kind calls no address that the platform administrator's list of allowed addresses governs: it opens what its configuration states (a server, a file, a path), not an http or https address.</remarks>
    protected override IGenericResult<System.Collections.Generic.IReadOnlyList<System.Uri>> DecideAddressesCalled(SqliteConnectionConfiguration configuration, ILogger logger)
        => GenericResult<System.Collections.Generic.IReadOnlyList<System.Uri>>.Success([]);

    /// <inheritdoc/>
    /// <remarks>
    /// Asked of the authentication method the connection names: its credential fields, read against the connection's
    /// authentication values. Names only; a credential's value is never read here (FDW-1086).
    /// </remarks>
    protected override IGenericResult<ConnectionCredentialSlots> DescribeCredentials(SqliteConnectionConfiguration configuration, ILogger logger)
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
    protected override IGenericResult<bool> DecideReadsStoredSecret(SqliteConnectionConfiguration configuration, ILogger logger)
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
        SqliteConnectionConfiguration configuration,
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
    private static IGenericResult<(string Method, IReadOnlyList<ConnectionCredentialField> Credentials)> CredentialsOf(SqliteConnectionConfiguration configuration, ILogger logger)
    {
        if (string.IsNullOrEmpty(configuration.AuthenticationType))
        {
            return GenericResult<(string Method, IReadOnlyList<ConnectionCredentialField> Credentials)>.Failure(
                ConnectionsResultCodes.ByName("CredentialsUndetermined"),
                logger,
                ResultDetails.Create("name", configuration.Name, "reason", "it names no authentication method"));
        }

        var authentication = SqliteAuthenticationTypes.ByName(configuration.AuthenticationType);
        if (authentication.IsEmpty)
        {
            return GenericResult<(string Method, IReadOnlyList<ConnectionCredentialField> Credentials)>.Failure(
                ConnectionsResultCodes.ByName("CredentialsUndetermined"),
                logger,
                ResultDetails.Create(
                    "name", configuration.Name,
                    "reason", $"authentication method '{configuration.AuthenticationType}' is not a Sqlite authentication method"));
        }

        return GenericResult<(string Method, IReadOnlyList<ConnectionCredentialField> Credentials)>.Success((configuration.AuthenticationType, authentication.Credentials));
    }
}
