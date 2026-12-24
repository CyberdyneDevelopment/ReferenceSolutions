using System;
using System.Threading;
using System.Threading.Tasks;
using Azure.Core;

namespace FdwReferenceSecretManagers.AzureKeyVault.CredentialTypes;

/// <summary>
/// Stands between the Azure clients and the credential of a type that does not say its error text can be shown (FDW-8599).
/// </summary>
/// <remarks>
/// <para>
/// A credential type that a host adds can be given the client secret, and the text of an error it throws may hold it. The Azure clients ask the
/// credential for a token on a call to the vault, and what they throw is caught, logged and put in results. So a failure is thrown again as a new
/// exception that states the credential type and the kind of error only. It has no inner exception and none of the original's data, so nothing
/// that catches it can reach the original text.
/// </para>
/// <para>
/// When the caller's own token is cancelled, a new cancel for that token is thrown, again without the original's text. A cancel that the type throws
/// by itself is a failure like any other.
/// </para>
/// </remarks>
internal sealed class HiddenErrorTextCredential : TokenCredential
{
    private readonly TokenCredential _inner;
    private readonly string _credentialType;

    /// <summary>Initializes a new instance of the <see cref="HiddenErrorTextCredential"/> class.</summary>
    /// <param name="inner">The credential the type built.</param>
    /// <param name="credentialType">The authentication method the configuration states, which a failure states.</param>
    internal HiddenErrorTextCredential(TokenCredential inner, string credentialType)
    {
        _inner = inner;
        _credentialType = credentialType;
    }

    /// <inheritdoc/>
    public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
    {
        try
        {
            return _inner.GetToken(requestContext, cancellationToken);
        }
        catch (Exception ex)
        {
            throw Hidden(ex, _credentialType, cancellationToken);
        }
    }

    /// <inheritdoc/>
    public override async ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken)
    {
        try
        {
            return await _inner.GetTokenAsync(requestContext, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Hidden(ex, _credentialType, cancellationToken);
        }
    }

    /// <summary>
    /// What is thrown in place of an error of a credential type that does not say its error text can be shown: the type and the kind of error only.
    /// </summary>
    /// <param name="error">The error the type threw. Only its kind is read.</param>
    /// <param name="credentialType">The authentication method the configuration states.</param>
    /// <param name="cancellationToken">The caller's token: when it is cancelled, a cancel is thrown.</param>
    /// <returns>The exception to throw.</returns>
    internal static Exception Hidden(Exception error, string credentialType, CancellationToken cancellationToken)
        => cancellationToken.IsCancellationRequested
            ? new OperationCanceledException(cancellationToken)
            : new InvalidOperationException(
                $"The Azure credential type '{credentialType}' failed with {error.GetType().Name}. Its error text is not shown, because the type does not say it can be.");
}
