using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Sqlite.Authentication;
using Fdw.Services.Connections.Sqlite;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Commands;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Services;

namespace FdwReferenceConnections.Sqlite;

/// <summary>
/// Builds SQLite connections, resolving the encryption key the connection's authentication type
/// declares (EncryptionKey) before handing the value to the factory. None needs nothing fetched.
/// </summary>
/// <remarks>
/// Mirrors MsSqlConnectionProvider: the authentication type decides whether a secret is needed, which
/// store holds it and under which key — those are its own properties. Fetching it is a different,
/// asynchronous job that belongs here, not in the factory.
/// </remarks>
public sealed class SqliteConnectionProvider : ImplementationServiceProviderBase<IGenericConnection, IConnectionImplementationConfiguration>, ISqliteConnectionProvider
{
    private readonly ISqliteConnectionFactory _factory;
    private readonly ISecretManagerProvider _secretManagerProvider;
    private readonly IAuthenticationContextAccessor _authenticationContext;
    private readonly ILogger<SqliteConnectionProvider> _logger;

    /// <summary>Initializes a new instance of the <see cref="SqliteConnectionProvider"/> class.</summary>
    /// <param name="factory">Builds the connection once everything it needs is in hand.</param>
    /// <param name="secretManagerProvider">Resolves the store the authentication type names.</param>
    /// <param name="authenticationContext">The ambient caller, set to the platform's scope for the lookup of the secret manager the connection's stored reference names (FDW-9246).</param>
    /// <param name="logger">The logger for this provider.</param>
    public SqliteConnectionProvider(
        ISqliteConnectionFactory factory,
        ISecretManagerProvider secretManagerProvider,
        IAuthenticationContextAccessor authenticationContext,
        ILogger<SqliteConnectionProvider>? logger = null)
    {
        _factory = factory;
        _secretManagerProvider = secretManagerProvider;
        _authenticationContext = authenticationContext;
        _logger = logger ?? NullLogger<SqliteConnectionProvider>.Instance;
    }

    /// <inheritdoc />
    public override async Task<IGenericResult<IGenericConnection>> Create(
        IConnectionImplementationConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        if (configuration is not SqliteConnectionConfiguration typed)
            return _factory.Create(configuration);

        // Both facts below are constructor-set facts about the authentication TYPE, so they are read before anything depends on the values.
        var authType = SqliteAuthenticationTypes.ByName(typed.AuthenticationType);

        // A connection with no AdditionalProperties is refused, naming it, when its method reads values; it is never read as one with no values (FDW-6360).
        if (typed.AdditionalProperties is null && (authType.RequiresSecret || authType.ExpectedProperties.Count > 0))
            return GenericResult<IGenericConnection>.Failure(SqliteConnectionProviderLogger.AdditionalPropertiesNotStated(_logger, typed.Name));

        // Cheap fast path next: None skips the values-dependent RequiredSecret(values) call entirely.
        if (!authType.RequiresSecret)
            return _factory.Create(typed, resolvedSecret: null);

        // The auth type writes its own failure to the logger it is given.
        var requirement = authType
            .RequiredSecret(new Dictionary<string, string?>(typed.AdditionalProperties!, StringComparer.OrdinalIgnoreCase), _logger);
        if (!requirement.IsSuccess)
            return requirement.ToNewResult<IGenericConnection>();

        if (requirement.Value.IsEmpty)
            return _factory.Create(typed, resolvedSecret: null);

        // The reference was stated by a platform administrator or minted by the credential store, so its manager is looked up in the platform's scope (FDW-9246).
        var manager = await _secretManagerProvider
            .Resolve(_authenticationContext, requirement.Value.ManagerName, cancellationToken).ConfigureAwait(false);
        if (!manager.IsSuccess || manager.Value is null)
            return manager.ToNewResult<IGenericConnection>();

        var secret = await manager.Value
            .ExecuteInPlatformScope(_authenticationContext, GetSecretManagerCommand.Latest(null, requirement.Value.KeyName), cancellationToken)
            .ConfigureAwait(false);
        if (!secret.IsSuccess || secret.Value is null)
            return secret.ToNewResult<IGenericConnection>();

        return _factory.Create(typed, secret.Value.GetStringValue());
    }
}
