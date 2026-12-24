using Fdw.Results;
using Fdw.Services.SecretManagers.Abstractions;
using FdwReferenceSecretManagers.AzureKeyVault.Configuration;
using FdwReferenceSecretManagers.AzureKeyVault.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSecretManagers.AzureKeyVault;

/// <summary>
/// Factory interface for creating Azure Key Vault secret manager service instances.
/// </summary>
/// <remarks>
/// Registered as singleton in DI (Phase 1) and resolved in Phase 2.
/// Follows the ServiceType pattern where dependencies are injected via constructor
/// and configuration is passed to the Get method at runtime.
/// </remarks>
public interface IAzureKeyVaultSecretManagerFactory : ISecretManagerServiceFactory<ISecretManager, AzureKeyVaultConfiguration>
{
    // Inherits Create(AzureKeyVaultConfiguration) from its base interface

    /// <summary>
    /// Gets a value indicating whether this factory builds a secret manager from a resolved client secret (FDW-8561).
    /// </summary>
    /// <remarks>
    /// A factory written before that member does not, so the default is false. The provider asks before it reads the secret, and logs its
    /// refusal, which the default <see cref="Create(AzureKeyVaultConfiguration, string)"/> has no logger to do.
    /// </remarks>
    bool AcceptsClientSecret => false;

    /// <summary>
    /// Creates the secret manager with the client secret its provider resolved (FDW-8561).
    /// </summary>
    /// <param name="configuration">The configuration, which holds no secret.</param>
    /// <param name="clientSecret">The resolved client secret, or null when the authentication method uses none.</param>
    /// <returns>The secret manager, or a failure with its code.</returns>
    /// <remarks>
    /// A factory written before this member does not know the secret. It still builds a manager that needs none, and it refuses one that
    /// was given a secret: it never drops the secret unseen.
    /// </remarks>
    IGenericResult<ISecretManager> Create(AzureKeyVaultConfiguration configuration, string? clientSecret)
        => clientSecret is null
            ? Create(configuration)
            : GenericResult<ISecretManager>.Failure(AzureKeyVaultCredentialLog.FactoryTakesNoClientSecret(NullLogger.Instance, configuration.Name));
}
