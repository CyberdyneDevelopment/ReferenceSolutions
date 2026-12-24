using Azure.Core;
using Fdw.Results;
using FdwReferenceSecretManagers.AzureKeyVault.Configuration;
using FdwReferenceSecretManagers.AzureKeyVault.CredentialTypes;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests.Steps;

/// <summary>
/// A credential type as a host adds one, which fails with the client secret it was given in its error text (FDW-8561).
/// </summary>
internal sealed class ThrowsWithItsSecretCredentialType() : AzureCredentialTypeBase(TypeName)
{
    /// <summary>The authentication method a row states to use this type.</summary>
    public const string TypeName = "ThrowsWithItsSecret";

    /// <summary>Gets the text this type last threw, or null when it has thrown none.</summary>
    public static string? Thrown { get; set; }

    public override bool RequiresClientSecret => true;

    public override TokenCredential Create(AzureKeyVaultConfiguration config)
        => throw new NotSupportedException("This type is built with an AzureCredentialContext.");

    public override IGenericResult<TokenCredential> Create(AzureKeyVaultConfiguration config, AzureCredentialContext context)
    {
        Thrown = $"The sign-in service refused the secret {context.ClientSecret}.";
        throw new InvalidOperationException(Thrown);
    }
}
