using System.Diagnostics.CodeAnalysis;
using Azure.Core;
using Fdw.Collections;
using Fdw.Results;
using FdwReferenceSecretManagers.AzureKeyVault.Configuration;

namespace FdwReferenceSecretManagers.AzureKeyVault.CredentialTypes;

/// <summary>
/// Base class for Azure credential types using the CRTP pattern.
/// </summary>
[ExcludeFromCodeCoverage]
public abstract class AzureCredentialTypeBase : TypeOptionBase<AzureCredentialTypeBase>, IAzureCredentialType
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AzureCredentialTypeBase"/> class.
    /// </summary>
    /// <param name="name">The name for this credential type.</param>
    protected AzureCredentialTypeBase(string name) : base(name) { }

    /// <inheritdoc/>
    public abstract TokenCredential Create(AzureKeyVaultConfiguration config);

    /// <inheritdoc/>
    public virtual bool RequiresClientSecret => false;

    /// <inheritdoc/>
    public virtual bool ErrorTextCanBeShown => false;

    /// <inheritdoc/>
    public virtual IGenericResult<TokenCredential> Create(AzureKeyVaultConfiguration config, AzureCredentialContext context)
        => GenericResult<TokenCredential>.Success(Create(config));
}
