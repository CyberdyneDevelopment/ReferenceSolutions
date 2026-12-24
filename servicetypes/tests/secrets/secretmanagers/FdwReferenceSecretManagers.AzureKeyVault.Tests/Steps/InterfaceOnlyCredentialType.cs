using Azure.Core;
using FdwReferenceSecretManagers.AzureKeyVault.Configuration;
using FdwReferenceSecretManagers.AzureKeyVault.CredentialTypes;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests.Steps;

/// <summary>A credential type that implements only the interface, as an outside type written before FDW-8599 does: it states nothing about its error text.</summary>
internal sealed class InterfaceOnlyCredentialType : IAzureCredentialType
{
    public int Id => 0;

    public string Name => "InterfaceOnly";

    public string Category => string.Empty;

    public TokenCredential Create(AzureKeyVaultConfiguration config) => throw new NotSupportedException("Only its answers are read.");
}
