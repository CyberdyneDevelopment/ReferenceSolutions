using Azure.Core;
using Fdw.Collections;
using Fdw.Results;
using FdwReferenceSecretManagers.AzureKeyVault.Configuration;

namespace FdwReferenceSecretManagers.AzureKeyVault.CredentialTypes;

/// <summary>
/// Defines a credential type for Azure Key Vault authentication.
/// </summary>
public interface IAzureCredentialType : ITypeOption<int, AzureCredentialTypeBase>
{
    /// <summary>
    /// Creates the Azure <see cref="TokenCredential"/> for this authentication method.
    /// </summary>
    /// <param name="config">The Azure Key Vault configuration.</param>
    /// <returns>A configured <see cref="TokenCredential"/> instance.</returns>
    TokenCredential Create(AzureKeyVaultConfiguration config);

    /// <summary>
    /// Gets a value indicating whether this method signs in with a client secret, which the provider then resolves
    /// from the secret manager the configuration states (FDW-8561).
    /// </summary>
    bool RequiresClientSecret => false;

    /// <summary>
    /// Gets a value indicating whether the text of an error this type's credential throws can be shown in results and logs (FDW-8599).
    /// </summary>
    /// <remarks>
    /// A type a host adds may be given the client secret, and its error text may hold it, so the default is false: the secret manager then puts a
    /// credential in front of it that states only the type and the kind of error. A type whose errors are Azure's own, which an operator needs to
    /// read, answers true.
    /// </remarks>
    bool ErrorTextCanBeShown => false;

    /// <summary>
    /// Creates the Azure <see cref="TokenCredential"/> for this authentication method, or says why it cannot.
    /// </summary>
    /// <param name="config">The Azure Key Vault configuration.</param>
    /// <param name="context">What the credential is built from besides its configuration.</param>
    /// <returns>The credential, or a failure with its code.</returns>
    IGenericResult<TokenCredential> Create(AzureKeyVaultConfiguration config, AzureCredentialContext context)
        => GenericResult<TokenCredential>.Success(Create(config));
}
