using System;
using System.Text;

namespace FdwReferenceSecretManagers.AzureKeyVault;

/// <summary>
/// The text an operator reads for a failure of an Azure Key Vault operation: the exception's own message, then the message of each inner exception whose text
/// the outer one does not already hold (FDW-8561).
/// </summary>
/// <remarks>
/// <para>
/// Why the inner text: Azure.Identity builds a credential's failure message from its inner exception, and with MSAL 4.83 it ends empty ("ClientSecretCredential
/// authentication failed: "): Azure's own error (for example AADSTS7000222) is only in the inner MsalServiceException, and a type that says its error text can be
/// shown must show it (FDW-8599).
/// </para>
/// <para>
/// What it does not change: a type that does not say its text can be shown reaches the handlers as an exception of the secret manager's own making, which states
/// only the type's name and has no inner exception (<c>HiddenErrorTextCredential</c>), so there is nothing more to walk to. A cancel is passed on as a cancel before
/// any handler asks for text.
/// </para>
/// </remarks>
internal static class ExceptionText
{
    /// <summary>Builds the text of <paramref name="error"/> and of its inner exceptions that say something the text does not already hold.</summary>
    /// <param name="error">The exception a handler caught.</param>
    /// <returns>The exception's message, followed by each inner message that adds to it.</returns>
    internal static string Of(Exception error)
    {
        var text = new StringBuilder(error.Message);
        for (var inner = error.InnerException; inner is not null; inner = inner.InnerException)
        {
            if (!text.ToString().Contains(inner.Message, StringComparison.Ordinal))
            {
                text.Append(' ').Append(inner.Message);
            }
        }

        return text.ToString();
    }
}
