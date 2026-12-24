using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.PostgreSql;
using Fdw.Services.Connections.PostgreSql.Authentication;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Commands;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.PostgreSql;

/// <summary>
/// Builds PostgreSQL connections, resolving any secret the connection's authentication type
/// declares before handing the value to the factory.
/// </summary>
/// <remarks>
/// The authentication type decides whether a secret is needed, which store holds it and under which
/// key — those are its own properties. Fetching it is a different job and it is asynchronous, so it
/// happens here. An implementation provider may know its implementation, so it can ask
/// <see cref="PostgreSqlAuthenticationTypes"/> directly; the domain provider may not.
/// </remarks>
public sealed class PostgreSqlConnectionProvider
    : ImplementationServiceProviderBase<IGenericConnection, IConnectionImplementationConfiguration>,
      IPostgreSqlConnectionProvider
{
    private readonly IPostgreSqlConnectionFactory _factory;
    private readonly ISecretManagerProvider _secretManagerProvider;
    private readonly IAuthenticationContextAccessor _authenticationContext;
    private readonly ILogger<PostgreSqlConnectionProvider> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgreSqlConnectionProvider"/> class.
    /// </summary>
    /// <param name="factory">Builds the connection once everything it needs is in hand.</param>
    /// <param name="secretManagerProvider">Resolves the store the authentication type names.</param>
    /// <param name="authenticationContext">The ambient caller, set to the platform's scope for the lookup of the secret manager the connection's stored reference names (FDW-9246).</param>
    /// <param name="logger">The logger for this provider.</param>
    public PostgreSqlConnectionProvider(
        IPostgreSqlConnectionFactory factory,
        ISecretManagerProvider secretManagerProvider,
        IAuthenticationContextAccessor authenticationContext,
        ILogger<PostgreSqlConnectionProvider>? logger = null)
    {
        _factory = factory;
        _secretManagerProvider = secretManagerProvider;
        _authenticationContext = authenticationContext;
        _logger = logger ?? NullLogger<PostgreSqlConnectionProvider>.Instance;
    }

    /// <inheritdoc />
    public override async Task<IGenericResult<IGenericConnection>> Create(
        IConnectionImplementationConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        if (configuration is not PostgreSqlConnectionConfiguration typed)
            return _factory.Create(configuration);

        // Both facts below are constructor-set facts about the authentication TYPE, so they are read before anything depends on the values.
        var authType = PostgreSqlAuthenticationTypes.ByName(typed.AuthenticationType);

        // A connection with no AdditionalProperties is refused, naming it, when its method reads values; it is never read as one with no values (FDW-6360).
        if (typed.AdditionalProperties is null && (authType.RequiresSecret || authType.ExpectedProperties.Count > 0))
            return GenericResult<IGenericConnection>.Failure(PostgreSqlConnectionProviderLogger.AdditionalPropertiesNotStated(_logger, typed.Name));

        // Cheap fast path next: None skips the values-dependent RequiredSecret(values) call entirely.
        if (!authType.RequiresSecret)
            return _factory.Create(typed, resolvedSecret: null);

        // The auth type writes its own failure to the logger it is given.
        var requirement = authType
            .RequiredSecret(new System.Collections.Generic.Dictionary<string, string?>(typed.AdditionalProperties!, System.StringComparer.OrdinalIgnoreCase), _logger);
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
