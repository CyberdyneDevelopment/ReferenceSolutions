using Fdw.Services;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.ServiceTypes;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Commands;
using FdwReferenceSecretManagers.HashiCorpVault.Auth;
using FdwReferenceSecretManagers.HashiCorpVault.Configuration;
using FdwReferenceSecretManagers.HashiCorpVault.Engines;
using FdwReferenceSecretManagers.HashiCorpVault.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSecretManagers.HashiCorpVault;

/// <summary>
/// Builds <see cref="HashiCorpVaultSecretManager"/> instances from a resolved
/// <see cref="HashiCorpVaultConfiguration"/> implementation record.
/// </summary>
/// <remarks>
/// <para>
/// Resolving this Vault manager's own login secret through ANOTHER secret manager is deliberate. The
/// alternative — a Vault token or AppRole secret id sitting in a PlatformConfiguration column — would put
/// the key to every secret in the same database the secrets were moved out of.
/// </para>
/// <para>
/// The secret-manager provider is taken as a <see cref="Lazy{T}"/> because this factory is resolved
/// from inside that same domain's scoped resolver lambda; touching the provider eagerly would
/// re-enter a lambda whose cache entry is not published yet, which hangs the host silently rather
/// than throwing (FDW-615).
/// </para>
/// <para>
/// The factory is a singleton, so it takes <see cref="IHttpClientFactory"/> and creates the client for each manager it builds: a <see cref="HttpClient"/> is registered transient,
/// and a singleton that held one would keep a single instance, and its handler, for the life of the process (FDW-4640).
/// </para>
/// </remarks>
public sealed class HashiCorpVaultSecretManagerFactory
    : ServiceFactoryBase<ISecretManager, HashiCorpVaultConfiguration>, IHashiCorpVaultSecretManagerFactory
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<HashiCorpVaultSecretManagerFactory> _logger;
    private readonly IHttpClientFactory _httpClients;
    private readonly Lazy<IDomainServiceProvider<ISecretManager, ISecretManagerImplementationConfiguration>> _secretManagers;

    /// <summary>Initializes a new instance of the <see cref="HashiCorpVaultSecretManagerFactory"/> class.</summary>
    /// <param name="loggerFactory">The logger factory for created services.</param>
    /// <param name="httpClients">The factory the HTTP client used to reach Vault is created from, once for each manager built.</param>
    /// <param name="secretManagers">Provider resolving the secret manager holding this Vault login's own secret.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="httpClients"/> or <paramref name="secretManagers"/> is null.</exception>
    public HashiCorpVaultSecretManagerFactory(
        ILoggerFactory? loggerFactory,
        IHttpClientFactory httpClients,
        Lazy<IDomainServiceProvider<ISecretManager, ISecretManagerImplementationConfiguration>> secretManagers)
    {
        _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
        _logger = _loggerFactory.CreateLogger<HashiCorpVaultSecretManagerFactory>();
        _httpClients = httpClients ?? throw new ArgumentNullException(nameof(httpClients));
        _secretManagers = secretManagers ?? throw new ArgumentNullException(nameof(secretManagers));
    }

    /// <summary>
    /// Gets the request timeout, in seconds, of a manager whose row states none: what its type declares, which a host can change at registration.
    /// </summary>
    /// <remarks>A factory built without its type has none, and then refuses a row that states none.</remarks>
    public int? DefaultRequestTimeoutSeconds { get; init; }

    /// <inheritdoc />
    public override IGenericResult<ISecretManager> Create(HashiCorpVaultConfiguration configuration)
    {
        if (configuration is null)
            return GenericResult<ISecretManager>.Failure(VaultLog.ConfigurationValueMissing(_logger, "(null)", nameof(configuration)));
        // NO FALLBACKS: each of these is required to reach Vault at all, and is reported by name.
        if (configuration.Address is not { Length: > 0 } address)
            return GenericResult<ISecretManager>.Failure(VaultLog.ConfigurationValueMissing(_logger, configuration.Name, nameof(configuration.Address)));
        if (configuration.Mount is not { Length: > 0 } mount)
            return GenericResult<ISecretManager>.Failure(VaultLog.ConfigurationValueMissing(_logger, configuration.Name, nameof(configuration.Mount)));
        if (configuration.Engine is not { Length: > 0 } engineName)
            return GenericResult<ISecretManager>.Failure(VaultLog.ConfigurationValueMissing(_logger, configuration.Name, nameof(configuration.Engine)));
        if (configuration.AuthMethod is not { Length: > 0 } authMethodName)
            return GenericResult<ISecretManager>.Failure(VaultLog.ConfigurationValueMissing(_logger, configuration.Name, nameof(configuration.AuthMethod)));

        // Why ByName and not a switch: both sets are TypeCollections precisely so a deployment can add
        // an engine or auth method in its own assembly. A switch would close sets meant to stay open.
        var engine = VaultSecretEngines.ByName(engineName);
        if (engine == VaultSecretEngines.NotFound)
            return GenericResult<ISecretManager>.Failure(VaultLog.OptionNotRegistered(_logger, configuration.Name, "secret engine", engineName));

        var authMethod = VaultAuthMethods.ByName(authMethodName);
        if (authMethod == VaultAuthMethods.NotFound)
            return GenericResult<ISecretManager>.Failure(VaultLog.OptionNotRegistered(_logger, configuration.Name, "auth method", authMethodName));

        var http = CreateClient(configuration);
        if (http.IsFailure || http.Value is null)
            return http.ToNewResult<ISecretManager>();

        return GenericResult<ISecretManager>.Success(
            new HashiCorpVaultSecretManager(
                _loggerFactory.CreateLogger<HashiCorpVaultSecretManager>(),
                configuration,
                new VaultApiClient(http.Value, _loggerFactory.CreateLogger<VaultApiClient>()),
                new VaultReadContext(
                    configuration.Name,
                    address,
                    mount,
                    engine,
                    authMethod,
                    ct => ResolveAuthSecret(configuration, authMethod, ct),
                    configuration.AuthRoleId,
                    configuration.AuthMount,
                    configuration.VaultNamespace)));
    }

    // Why the timeout is set here and not on the named client: each manager has its own, and the factory creates a client for each manager.
    private IGenericResult<HttpClient> CreateClient(HashiCorpVaultConfiguration configuration)
    {
        // No number in code (FDW-8562): the row's own timeout, else the one its type declares.
        var timeout = DeclaredSeconds.Effective(
            configuration.RequestTimeoutSeconds, DefaultRequestTimeoutSeconds, "HashiCorpVault", nameof(configuration.RequestTimeoutSeconds), _logger);
        if (timeout.IsFailure)
            return timeout.ToNewResult<HttpClient>();

        var client = _httpClients.CreateClient(VaultHttpClient.Name);
        try
        {
            client.Timeout = TimeSpan.FromSeconds(timeout.Value);
            return GenericResult<HttpClient>.Success(client);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            // Why a catch and not a check: the longest timeout is HttpClient's own limit, and no number here repeats it.
            client.Dispose();
            return GenericResult<HttpClient>.Failure(VaultLog.RequestTimeoutNotAccepted(_logger, ex, configuration.Name, timeout.Value));
        }
    }

    // Why async and deferred rather than resolved in Create: IServiceFactory.Create is synchronous
    // across every FDW domain, so resolving here would mean blocking on a task inside factory
    // construction — the deadlock the VSTHRD002 analyzer refuses. Deferring also means a workload
    // assertion is read when it is used rather than when the manager was built, and those rotate.
    private async Task<IGenericResult<string>> ResolveAuthSecret(
        HashiCorpVaultConfiguration typed,
        IVaultAuthMethod authMethod,
        CancellationToken cancellationToken)
    {
        if (!authMethod.RequiresStoredSecret)
        {
            // A workload-identity method reads its assertion from the environment at login time.
            if (typed.AuthAssertionLocation is not { Length: > 0 } location)
                return GenericResult<string>.Failure(
                    VaultLog.ConfigurationValueMissing(_logger, typed.Name, nameof(typed.AuthAssertionLocation)));

            return Environment.GetEnvironmentVariable(location) is { Length: > 0 } assertion
                ? GenericResult<string>.Success(assertion)
                : GenericResult<string>.Failure(
                    VaultLog.ConfigurationValueMissing(_logger, typed.Name, location));
        }

        if (typed.AuthSecretManagerName is not { Length: > 0 } secretManagerName)
            return GenericResult<string>.Failure(VaultLog.ConfigurationValueMissing(_logger, typed.Name, nameof(typed.AuthSecretManagerName)));
        if (typed.AuthSecretKeyName is not { Length: > 0 } secretKeyName)
            return GenericResult<string>.Failure(VaultLog.ConfigurationValueMissing(_logger, typed.Name, nameof(typed.AuthSecretKeyName)));

        // Why: a login secret that can only be read through this manager would start this read again, without end (FDW-8574). The mark lasts
        // until the read below has ended, however it ends.
        if (!SecretReadScope.TryEnter(typed.Id, out var reading))
            return GenericResult<string>.Failure(VaultLog.SecretReadLoop(_logger, typed.Name, secretManagerName));

        using (reading)
        {
            var provider = await _secretManagers.Value.Get(secretManagerName, cancellationToken).ConfigureAwait(false);
            if (!provider.IsSuccess || provider.Value is null)
                return provider.ToNewResult<string>();

            var resolved = await provider.Value
                .Execute(GetSecretManagerCommand.Latest(container: null, secretKey: secretKeyName), cancellationToken)
                .ConfigureAwait(false);
            if (!resolved.IsSuccess || resolved.Value is null)
                return resolved.ToNewResult<string>();

            using var secretValue = resolved.Value;
            return secretValue.GetStringValue() is { Length: > 0 } login
                ? GenericResult<string>.Success(login)
                : GenericResult<string>.Failure(VaultLog.ConfigurationValueMissing(_logger, typed.Name, secretKeyName));
        }
    }



}
