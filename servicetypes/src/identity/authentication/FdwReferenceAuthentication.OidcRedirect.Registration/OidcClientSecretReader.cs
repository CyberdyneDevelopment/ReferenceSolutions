using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Commands;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceAuthentication.OidcRedirect.Registration;

/// <summary>
/// Reads the client secret an authority row names, in the platform's scope (FDW-9246).
/// </summary>
/// <remarks>
/// The authority row is the platform's own statement of the secret manager and the secret, and the platform's secrets are rows of the system tenant, which only the system context reads: so the
/// manager is looked up and the secret read in the platform's scope, each ending before it returns. The value is used, and the exchange with the token endpoint runs, in the caller's own session.
/// </remarks>
public sealed class OidcClientSecretReader
{
    private readonly ISecretManagerProvider _secretManagers;
    private readonly IAuthenticationContextAccessor _authenticationContext;

    /// <summary>Initializes a new instance of the <see cref="OidcClientSecretReader"/> class.</summary>
    /// <param name="secretManagers">The secret manager provider.</param>
    /// <param name="authenticationContext">The ambient accessor the platform's scope is set on.</param>
    public OidcClientSecretReader(ISecretManagerProvider secretManagers, IAuthenticationContextAccessor authenticationContext)
    {
        _secretManagers = secretManagers;
        _authenticationContext = authenticationContext;
    }

    /// <summary>Reads the secret the authority row names.</summary>
    /// <param name="managerName">The secret manager's name, as the authority row states it.</param>
    /// <param name="secretKey">The secret's name, as the authority row states it.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The secret's value; the failure of the lookup or of the read.</returns>
    public async Task<IGenericResult<SecretValue>> Read(string managerName, string secretKey, CancellationToken cancellationToken = default)
    {
        var manager = await _secretManagers.Resolve(_authenticationContext, managerName, cancellationToken).ConfigureAwait(false);
        if (!manager.IsSuccess || manager.Value is null)
            return manager.ToNewResult<SecretValue>();

        return await manager.Value
            .ExecuteInPlatformScope(_authenticationContext, GetSecretManagerCommand.Latest(container: null, secretKey: secretKey), cancellationToken)
            .ConfigureAwait(false);
    }
}
