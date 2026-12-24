using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Fdw.Collections;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using FdwReferenceSecretManagers.Sqlite.Configuration;
using Fdw.Results;
using Fdw.ServiceTypes;
using System.Collections.Generic;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSecretManagers.Sqlite.Registration;

/// <summary>
/// Service type definition for the SQLite secret manager.
/// Handles two-phase registration lifecycle for SQLite file-based secret storage.
/// </summary>
/// <remarks>
/// <para>
/// This service type uses the two-phase registration pattern:
/// <list type="bullet">
/// <item><description>Phase 1: Register factory and dependencies with main DI container</description></item>
/// <item><description>Phase 2: Resolve factory from DI and register with provider</description></item>
/// </list>
/// </para>
/// <para>
/// Configuration is loaded from "SecretManagers:Sqlite" sections in appsettings.json
/// or from the sec.SqliteSecretManager table in the configuration database.
/// </para>
/// </remarks>
[Implementation(typeof(SecretManagerTypes), "Sqlite")]
public sealed class SqliteSecretManagerType
    : SecretManagerTypeBase<ISecretManager, ISqliteSecretManagerFactory, SqliteSecretManagerConfiguration>
{
    /// <summary>
    /// Gets the tuning defaults this type carries (FDW-3823), CommandTimeoutSeconds 30 (FDW-4904): a configuration that states its own value uses
    /// it, and a host can change one at registration with ServiceTypeDefaults.Override.
    /// </summary>
    public override IReadOnlyDictionary<string, object> DeclaredDefaults
        => _declaredDefaults ??= ServiceTypeDefaults.With(base.DeclaredDefaults, (nameof(SqliteSecretManagerConfiguration.CommandTimeoutSeconds), 30));

    private IReadOnlyDictionary<string, object>? _declaredDefaults;

    /// <inheritdoc/>
    /// <remarks>Its factory needs only a logger factory, but the manager keeps its secrets in a SQLite database whose connection is configured through the store; ruled not buildable from a declaration alone by release-1.6.0-manager (FDW-6331).</remarks>
    public override bool BuildableFromDeclarationAlone => false;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteSecretManagerType"/> class.
    /// </summary>
    public SqliteSecretManagerType()
        : base(
            name: "Sqlite",
            sectionName: "Sqlite",
            displayName: "SQLite",
            description: "Secret manager that stores and retrieves secrets from a SQLite database file with version-on-write support",
            supportedSecretStores: ["Sqlite"],
            supportedSecretTypes: ["Password", "ConnectionString", "ApiKey", "Token"],
            supportsRotation: false,
            supportsVersioning: true,
            supportsSoftDelete: true,
            supportsAccessPolicies: false,
            maxSecretSizeBytes: int.MaxValue, // TEXT column — no practical limit
            supportsBatchOperations: true,
            supportsExpiration: true,
            defaultContainerName: "SqliteSecretManagerConfiguration")
    {
        // Why Initialize: this wiring needs a LIVE container, and Register runs while the
        // container is still being built.
        Initialization((host, loggerFactory) =>
        {
            var services = host.Services;
            var provider = services.GetRequiredService<ISecretManagerProvider>();

            // Resolve factory from DI (registered in Phase 1)

            // Register factory instance with provider
            var factoryResult = provider.Register(Name, () => services.GetRequiredService<ISqliteSecretManagerProvider>());

            // Why: Typed body providers are registered with the header provider (SecretManagerConfigurationProvider)
            // via discriminator dispatch. SqliteSecretManagerConfiguration does not inherit
            // SecretManagerConfiguration — it implements ISecretManagerImplementationConfiguration directly.
            var headerResult = services.GetRequiredService<ISecretManagerConfigurationProvider>().Register(Name, services.GetRequiredService<ISqliteSecretManagerConfigurationProvider>());

            if (!factoryResult.IsSuccess) return factoryResult.ToNewResult<IHost>();
            if (!headerResult.IsSuccess) return headerResult.ToNewResult<IHost>();

            return GenericResult<IHost>.Success(host);
        });

        Configuration(builder =>
        {

    
            return GenericResult<IHostApplicationBuilder>.Success(builder);
        });

        Registration((builder, loggerFactory) =>
        {
            // The command timeout (FDW-4904) is read once, here, where a host has had its chance to change it, and the factory takes the value.
            var commandTimeout = DeclaredSeconds.Resolve(this, nameof(SqliteSecretManagerConfiguration.CommandTimeoutSeconds), (loggerFactory ?? NullLoggerFactory.Instance).CreateLogger<SqliteSecretManagerType>());
            if (commandTimeout.IsFailure) return commandTimeout.ToNewResult<IHostApplicationBuilder>();

            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(ISqliteSecretManagerFactory),
                sp => new SqliteSecretManagerFactory(sp.GetService<ILoggerFactory>()) { DefaultCommandTimeoutSeconds = commandTimeout.Value },
                ServiceLifetime.Singleton));
            builder.Services.TryAdd(new ServiceDescriptor(
                typeof(ISqliteSecretManagerProvider), typeof(SqliteSecretManagerProvider), ServiceLifetime.Singleton));

            // Why: the gateway is resolved per call, so cfg resolution is deferred to first runtime query, avoiding
            // circular dependency with the DataGateway that hasn't been built yet at registration time.
            // DataStore flows from TypeCollection.Configure() so the connection is never hardcoded here.
            builder.Services.AddSingleton<ISqliteSecretManagerConfigurationProvider, SqliteSecretManagerConfigurationProvider>(sp => new SqliteSecretManagerConfigurationProvider(
                sp.GetRequiredService<ILoggerFactory>().CreateLogger<SqliteSecretManagerConfigurationProvider>(),
                sp.GetRequiredService<IConfigurationGatewayProvider>(),
                SecretManagerTypes.ConfigurationConnection, PathName, Container));

            // Why: RegisterFactory (below) requires SecretManagerConfigurationProvider (the shared header
            // provider for the whole SecretManager domain) to already be registered. TryAddSingleton inside
            // RegisterDomainConfiguration makes this idempotent — every secret manager option calls it, first
            // registration wins.
            return GenericResult<IHostApplicationBuilder>.Success(builder);
    
        });

    }



}