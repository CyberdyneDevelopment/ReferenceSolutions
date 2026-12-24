using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services;
using Fdw.Services.Abstractions;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Commands;
using Fdw.ServiceTypes;
using FdwReferenceSecretManagers.AzureKeyVault.Configuration;
using FdwReferenceSecretManagers.AzureKeyVault.CredentialTypes;
using FdwReferenceSecretManagers.AzureKeyVault.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSecretManagers.AzureKeyVault.Registration;

/// <summary>
/// Builds the AzureKeyVaultSecretManager implementation.
/// </summary>
/// <remarks>
/// Resolves nothing, so it completes synchronously. The provider contract is asynchronous because
/// RESOLVING may be; an implementation with nothing to fetch has nothing to await.
/// </remarks>
public sealed class AzureKeyVaultSecretManagerProvider : ImplementationServiceProviderBase<ISecretManager, ISecretManagerImplementationConfiguration>, IAzureKeyVaultSecretManagerProvider
{
    private readonly IAzureKeyVaultSecretManagerFactory _factory;
    private readonly Lazy<IDomainServiceProvider<ISecretManager, ISecretManagerImplementationConfiguration>> _secretManagers;
    private readonly ILogger<AzureKeyVaultSecretManagerProvider> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AzureKeyVaultSecretManagerProvider"/> class.
    /// </summary>
    /// <param name="factory">The factory that builds the secret manager.</param>
    /// <param name="secretManagers">
    /// The provider of the secret manager that holds the client secret. Lazy because this provider belongs to that same domain: resolving
    /// it while the domain is being resolved hangs the host (FDW-615).
    /// </param>
    /// <param name="logger">The logger.</param>
    public AzureKeyVaultSecretManagerProvider(
        IAzureKeyVaultSecretManagerFactory factory,
        Lazy<IDomainServiceProvider<ISecretManager, ISecretManagerImplementationConfiguration>> secretManagers,
        ILogger<AzureKeyVaultSecretManagerProvider>? logger = null)
    {
        _factory = factory;
        _secretManagers = secretManagers;
        _logger = logger ?? NullLogger<AzureKeyVaultSecretManagerProvider>.Instance;
    }

    /// <inheritdoc/>
    public override async Task<IGenericResult<ISecretManager>> Create(
        ISecretManagerImplementationConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        // Another configuration type goes to the factory, which refuses it and states its type.
        if (configuration is not AzureKeyVaultConfiguration typed)
            return _factory.Create(configuration);

        // Why before the reference: a row from an earlier release states a secret and no reference, and is told about the secret (FDW-8561).
        if (typed.StoredSecretField() is { } field)
            return GenericResult<ISecretManager>.Failure(AzureKeyVaultCredentialLog.StoredSecretRefused(_logger, typed.Name, field));

        // An unregistered method needs no secret here: the factory refuses it.
        var credentialType = AzureCredentialTypes.ByName(typed.AuthenticationMethod ?? string.Empty);
        if (!credentialType.RequiresClientSecret)
            return _factory.Create(typed, clientSecret: null);

        // Why before the read: a secret the factory cannot take is never read.
        if (!_factory.AcceptsClientSecret)
            return GenericResult<ISecretManager>.Failure(AzureKeyVaultCredentialLog.FactoryTakesNoClientSecret(_logger, typed.Name));

        var secret = await ResolveClientSecret(typed, credentialType.Name, cancellationToken).ConfigureAwait(false);
        return secret.IsSuccess
            ? _factory.Create(typed, secret.Value)
            : secret.ToNewResult<ISecretManager>();
    }

    private async Task<IGenericResult<string>> ResolveClientSecret(
        AzureKeyVaultConfiguration configuration,
        string authenticationMethod,
        CancellationToken cancellationToken)
    {
        if (configuration.ClientSecretManagerName is not { Length: > 0 } managerName)
            return GenericResult<string>.Failure(AzureKeyVaultCredentialLog.ValueMissing(
                _logger, configuration.Name, nameof(configuration.ClientSecretManagerName), authenticationMethod));
        if (configuration.ClientSecretKeyName is not { Length: > 0 } keyName)
            return GenericResult<string>.Failure(AzureKeyVaultCredentialLog.ValueMissing(
                _logger, configuration.Name, nameof(configuration.ClientSecretKeyName), authenticationMethod));

        // The shared check (FDW-8574): the mark reaches reads through secret managers of every kind and lasts until the read below has ended.
        if (!SecretReadScope.TryEnter(configuration.Id, out var reading))
            return GenericResult<string>.Failure(AzureKeyVaultCredentialLog.SecretReferenceLoop(_logger, configuration.Name));

        using var scope = reading;
        var manager = await _secretManagers.Value.Get(managerName, cancellationToken).ConfigureAwait(false);
        if (!manager.IsSuccess)
            return GenericResult.Caused(manager, AzureKeyVaultCredentialLog.ClientSecretReadFailed(_logger, configuration.Name, managerName, keyName))
                .ToNewResult<string>();
        if (manager.Value is null)
            return GenericResult<string>.Failure(AzureKeyVaultCredentialLog.ClientSecretReadFailed(_logger, configuration.Name, managerName, keyName));

        var read = await manager.Value
            .Execute(GetSecretManagerCommand.Latest(container: null, secretKey: keyName), cancellationToken)
            .ConfigureAwait(false);
        if (!read.IsSuccess)
            return GenericResult.Caused(read, AzureKeyVaultCredentialLog.ClientSecretReadFailed(_logger, configuration.Name, managerName, keyName))
                .ToNewResult<string>();
        if (read.Value is null)
            return GenericResult<string>.Failure(AzureKeyVaultCredentialLog.ClientSecretReadFailed(_logger, configuration.Name, managerName, keyName));

        using var value = read.Value;
        return value.GetStringValue() is { Length: > 0 } clientSecret
            ? GenericResult<string>.Success(clientSecret)
            : GenericResult<string>.Failure(AzureKeyVaultCredentialLog.ClientSecretReadFailed(_logger, configuration.Name, managerName, keyName));
    }
}
