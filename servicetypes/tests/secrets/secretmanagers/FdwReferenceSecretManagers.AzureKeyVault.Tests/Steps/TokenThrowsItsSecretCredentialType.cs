using Azure.Core;
using Fdw.Results;
using FdwReferenceSecretManagers.AzureKeyVault.Configuration;
using FdwReferenceSecretManagers.AzureKeyVault.CredentialTypes;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests.Steps;

/// <summary>
/// A credential type as a host adds one, which keeps the default answer to whether its error text can be shown (FDW-8599). Its credential fails, when
/// it is asked for a token, in the way <see cref="Kind"/> states, with the client secret it was given in the text.
/// </summary>
internal sealed class TokenThrowsItsSecretCredentialType() : AzureCredentialTypeBase(TypeName)
{
    /// <summary>The authentication method a row states to use this type.</summary>
    public const string TypeName = "TokenThrowsItsSecret";

    /// <summary>Gets or sets how the credential fails, in the words of the feature file.</summary>
    public static string Kind { get; set; } = "nothing";

    /// <summary>Gets or sets the whole text of what the type last threw, inner exceptions included, or null when it has thrown nothing.</summary>
    public static string? Thrown { get; set; }

    /// <summary>Gets or sets what completes when the credential is first asked for a token.</summary>
    public static TaskCompletionSource Asked { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override bool RequiresClientSecret => true;

    // The older constructor builds the credential from the row alone, so the secret it can hold is one the row still states.
    public override TokenCredential Create(AzureKeyVaultConfiguration config)
    {
        if (string.Equals(Kind, "an error while it builds its credential", StringComparison.Ordinal))
            throw Record(new InvalidOperationException($"The credential could not be built with the secret {config.ClientSecret}."));

        return new SecretThrowingTokenCredential(config.ClientSecret);
    }

    public override IGenericResult<TokenCredential> Create(AzureKeyVaultConfiguration config, AzureCredentialContext context)
        => GenericResult<TokenCredential>.Success(new SecretThrowingTokenCredential(context.ClientSecret));

    /// <summary>Keeps the whole text of an exception that is about to be thrown, and gives it back.</summary>
    /// <param name="thrown">The exception.</param>
    /// <returns>The same exception.</returns>
    public static Exception Record(Exception thrown)
    {
        Thrown = thrown.ToString();
        return thrown;
    }
}
