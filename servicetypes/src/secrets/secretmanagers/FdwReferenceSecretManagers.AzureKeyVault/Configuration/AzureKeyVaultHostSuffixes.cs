using System.Collections.Generic;
using System.Linq;
using Fdw.Results;
using Fdw.ServiceTypes;
using Fdw.Services.SecretManagers;
using FdwReferenceSecretManagers.AzureKeyVault.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.AzureKeyVault.Configuration;

/// <summary>
/// Which hosts an Azure Key Vault address may be on (FDW-8804): the suffixes the Azure Key Vault secret manager type declares, or the ones a host set
/// when it registered its services.
/// </summary>
/// <remarks>
/// The type declares the public cloud's suffix as its default. A host that uses a vault in another Azure cloud, or a managed HSM, changes the list with
/// <c>ServiceTypeDefaults.Override(option, AzureKeyVaultHostSuffixes.Field, new[] { ... })</c> before it registers; the value is a list of strings.
/// It is read each time an address is checked, because a host's override is recorded after the validator is built.
/// </remarks>
public static class AzureKeyVaultHostSuffixes
{
    /// <summary>The name the type declares the accepted host suffixes under.</summary>
    public const string Field = "VaultHostSuffixes";

    /// <summary>Reads the host suffixes a vault address may end in.</summary>
    /// <param name="logger">The logger of the caller.</param>
    /// <returns>The suffixes; a failure when the type is not registered or declares no usable list.</returns>
    public static IGenericResult<IReadOnlyList<string>> Resolve(ILogger logger)
    {
        var type = SecretManagerTypes.ByName(AzureKeyVaultConfiguration.ConfigurationName);
        if (ReferenceEquals(type, SecretManagerTypes.NotFound))
            return GenericResult<IReadOnlyList<string>>.Failure(AzureKeyVaultHostLog.TypeNotRegistered(logger, AzureKeyVaultConfiguration.ConfigurationName));

        return ServiceTypeDefaults.TryResolve(type, Field, out var declared)
               && declared is IReadOnlyList<string> { Count: > 0 } suffixes
               && suffixes.All(suffix => !string.IsNullOrWhiteSpace(suffix))
            ? GenericResult<IReadOnlyList<string>>.Success(suffixes)
            : GenericResult<IReadOnlyList<string>>.Failure(AzureKeyVaultHostLog.HostSuffixesNotDeclared(logger, type.Name, Field));
    }
}
