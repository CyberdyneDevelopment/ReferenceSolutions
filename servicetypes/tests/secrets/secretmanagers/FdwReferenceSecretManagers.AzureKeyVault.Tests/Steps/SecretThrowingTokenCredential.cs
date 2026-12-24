using Azure;
using Azure.Core;
using Azure.Identity;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests.Steps;

/// <summary>The credential of <see cref="TokenThrowsItsSecretCredentialType"/>: it fails as <see cref="TokenThrowsItsSecretCredentialType.Kind"/> states.</summary>
internal sealed class SecretThrowingTokenCredential(string? secret) : TokenCredential
{
    private const string Token = "stub-access-token";

    public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
        => GetTokenAsync(requestContext, cancellationToken).AsTask().GetAwaiter().GetResult();

    public override async ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken)
    {
        TokenThrowsItsSecretCredentialType.Asked.TrySetResult();
        var text = $"The sign-in service refused the secret {secret}.";
        switch (TokenThrowsItsSecretCredentialType.Kind)
        {
            case "nothing":
                return new AccessToken(Token, DateTimeOffset.UtcNow.AddHours(1));
            case "an error":
                throw TokenThrowsItsSecretCredentialType.Record(new InvalidOperationException(text));
            case "an authentication error":
                throw TokenThrowsItsSecretCredentialType.Record(new AuthenticationFailedException(text));
            case "a request error":
                throw TokenThrowsItsSecretCredentialType.Record(new RequestFailedException(text));
            case "an error with the secret only inside":
                throw TokenThrowsItsSecretCredentialType.Record(new InvalidOperationException("The sign-in failed.", new InvalidOperationException(text)));
            case "a cancel":
                throw TokenThrowsItsSecretCredentialType.Record(new OperationCanceledException(text));
            case "a cancel when the caller cancels":
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    // The caller cancelled: the type now throws a cancel of its own that holds the secret.
                }

                throw TokenThrowsItsSecretCredentialType.Record(new OperationCanceledException(text, cancellationToken));
            default:
                throw new InvalidOperationException($"The feature states a kind of failure this credential does not know: {TokenThrowsItsSecretCredentialType.Kind}");
        }
    }
}
