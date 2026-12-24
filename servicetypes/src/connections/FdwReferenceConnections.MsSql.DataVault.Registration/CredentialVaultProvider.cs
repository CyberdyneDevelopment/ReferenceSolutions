using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Results;
using Fdw.Services;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.DataVault;
using Fdw.Services.DataVault.Abstractions;
using Fdw.Services.DataVault.Logging;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Commands;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.DataVault.Registration;

/// <summary>
/// Builds the CredentialVault implementation: resolves the vault's connection and pepper, then hands them to
/// <see cref="ICredentialVaultFactory"/>, which builds synchronously (FDW-8471).
/// </summary>
/// <remarks>
/// The same pattern as <c>MsSqlConnectionProvider</c>: the implementation provider is the asynchronous step and does the I/O, and the
/// factory builds from what it is handed. The vault's connection is a declared one, so its store is the host's, never a
/// ConfigurationDb row a user route can name (FDW-1084).
/// </remarks>
public sealed class CredentialVaultProvider : ImplementationServiceProviderBase<IDataVault, IDataVaultImplementationConfiguration>, ICredentialVaultProvider
{
    private readonly ICredentialVaultFactory _factory;
    private readonly IDeclaredConnectionProvider _connectionProvider;
    private readonly ISecretManagerProvider _secretManagerProvider;
    private readonly IAuthenticationContextAccessor _authContextAccessor;
    private readonly ILogger<CredentialVaultProvider> _logger;

    /// <summary>Initializes a new instance of the <see cref="CredentialVaultProvider"/> class.</summary>
    /// <param name="factory">Builds the vault from its configuration, connection and pepper.</param>
    /// <param name="connectionProvider">Builds the vault's single data connection by name, a connection the host declares.</param>
    /// <param name="secretManagerProvider">Resolves the secret manager that holds the pepper.</param>
    /// <param name="authContextAccessor">Elevated to system context while the connection and pepper are read.</param>
    /// <param name="logger">The logger.</param>
    public CredentialVaultProvider(
        ICredentialVaultFactory factory,
        IDeclaredConnectionProvider connectionProvider,
        ISecretManagerProvider secretManagerProvider,
        IAuthenticationContextAccessor authContextAccessor,
        ILogger<CredentialVaultProvider>? logger = null)
    {
        _factory = factory;
        _connectionProvider = connectionProvider;
        _secretManagerProvider = secretManagerProvider;
        _authContextAccessor = authContextAccessor;
        _logger = logger ?? NullLogger<CredentialVaultProvider>.Instance;
    }

    /// <inheritdoc/>
    public override async Task<IGenericResult<IDataVault>> Create(
        IDataVaultImplementationConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        // Another configuration type goes to the factory, whose base refuses it naming both types, as MsSqlConnectionProvider does. Why the cast:
        // FDW 1.x's IDataVaultFactory also extends IAsyncServiceFactory, whose Create(configuration, cancellationToken = default) is applicable
        // too and wins, returning a Task this async method cannot return (CS4016, fdw180-reviewer). The cast picks the synchronous Create.
        if (configuration is not SqlDataVaultConfiguration body)
            return ((IServiceFactory<IDataVault>)_factory).Create(configuration);

        var vaultName = body.Id.ToString();
        var resolved = await ResolveConnectionAndPepper(body, vaultName, cancellationToken).ConfigureAwait(false);
        return resolved.IsSuccess
            ? _factory.Create(body, resolved.Value.Connection, resolved.Value.Pepper)
            : resolved.ToNewResult<IDataVault>();
    }

    // Moved whole from CredentialVaultFactory (FDW-8471), which had it from DataVaultProvider: the same checks in the same order, the same
    // DataVaultLog events.
    private async Task<IGenericResult<(IDataConnection Connection, byte[] Pepper)>> ResolveConnectionAndPepper(
        SqlDataVaultConfiguration body, string vaultName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.ConnectionName))
            return GenericResult<(IDataConnection, byte[])>.Failure(DataVaultLog.ConnectionNameMissing(_logger, vaultName));
        if (string.IsNullOrWhiteSpace(body.SecretManagerName))
            return GenericResult<(IDataConnection, byte[])>.Failure(DataVaultLog.SecretManagerNameMissing(_logger, vaultName));
        if (string.IsNullOrWhiteSpace(body.PepperSecretName))
            return GenericResult<(IDataConnection, byte[])>.Failure(DataVaultLog.PepperSecretNameMissing(_logger, vaultName));

        // Why system context: the vault's connection (AuthDb, declared by the host) and its pepper are platform
        // secrets, and the pepper is read through the secret manager as the platform. Whoever
        // triggers this -- a login, a user changing their own password, a PAT being minted -- has
        // already been authorized for THAT operation by the service or endpoint above; reading the
        // vault's own plumbing is the platform's job, never the caller's.
        using var systemScope = new SystemAuthenticationContextScope(_authContextAccessor);

        // Why Caused on a failed lookup (FDW-8491): the upstream failure is passed up with its own code and category, and the vault's message
        // says where it surfaced after it. A cancel stays a cancel. Only a success that brought no value is a new failure: there is no upstream
        // failure to pass up.
        var connectionResult = await _connectionProvider.Get(body.ConnectionName, cancellationToken).ConfigureAwait(false);
        if (!connectionResult.IsSuccess)
            return GenericResult.Caused(connectionResult, DataVaultLog.ConnectionResolveFailed(_logger, vaultName, body.ConnectionName))
                .ToNewResult<(IDataConnection, byte[])>();

        if (connectionResult.Value is null)
            return GenericResult<(IDataConnection, byte[])>.Failure(DataVaultLog.ConnectionResolveFailed(_logger, vaultName, body.ConnectionName));

        var managerResult = await _secretManagerProvider.Get(body.SecretManagerName, cancellationToken).ConfigureAwait(false);
        if (!managerResult.IsSuccess)
            return GenericResult.Caused(managerResult, DataVaultLog.SecretManagerResolveFailed(_logger, vaultName, body.SecretManagerName))
                .ToNewResult<(IDataConnection, byte[])>();

        if (managerResult.Value is null)
            return GenericResult<(IDataConnection, byte[])>.Failure(DataVaultLog.SecretManagerResolveFailed(_logger, vaultName, body.SecretManagerName));

        var secretResult = await managerResult.Value
            .Execute(GetSecretManagerCommand.Latest(container: null, secretKey: body.PepperSecretName), cancellationToken)
            .ConfigureAwait(false);
        if (!secretResult.IsSuccess)
            return GenericResult.Caused(secretResult, DataVaultLog.PepperReadFailed(_logger, vaultName, body.SecretManagerName, body.PepperSecretName))
                .ToNewResult<(IDataConnection, byte[])>();

        if (secretResult.Value is not SecretValue secret)
            return GenericResult<(IDataConnection, byte[])>.Failure(DataVaultLog.PepperReadFailed(_logger, vaultName, body.SecretManagerName, body.PepperSecretName));

        byte[] pepper;
        using (secret)
        {
            pepper = secret.IsBinary
                ? secret.GetBinaryValue()
                : Encoding.UTF8.GetBytes(secret.GetStringValue());
        }

        if (pepper.Length == 0)
            return GenericResult<(IDataConnection, byte[])>.Failure(DataVaultLog.PepperEmpty(_logger, vaultName));

        return GenericResult<(IDataConnection, byte[])>.Success((connectionResult.Value, pepper));
    }
}
