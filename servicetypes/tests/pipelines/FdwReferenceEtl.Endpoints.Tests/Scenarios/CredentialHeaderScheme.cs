using System.Security.Claims;
using System.Text.Encodings.Web;
using Fdw.Claims.Abstractions;
using Fdw.Services.Authentication.Authorization;
using Fdw.Web.RestEndpoints.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FdwReferenceEtl.Endpoints.Tests.Scenarios;

/// <summary>
/// Authenticates a caller of ProjectAuthorizationTargets.feature (FDW-9798) from three headers: the kind of credential it came with (a name in FDW's
/// <see cref="CredentialKinds"/>), the permissions it holds, and the tenant ids its tenant authorization details reach. The identity's authentication
/// type starts with that kind's scheme prefix, as the identities of FDW's own API key, session and bearer handlers do, so FDW's target check judges
/// the caller by the kind it states (FDW-9787). Each detail is one <c>authorization_details</c> claim, as a principal read from a token carries it
/// (FDW's <see cref="AuthorizationDetailClaims"/>). No permissions header, no identity.
/// </summary>
public sealed class CredentialHeaderScheme(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>The scheme's name.</summary>
    public const string Name = "ProjectTargets";

    /// <summary>The header that names the caller's kind of credential, as <see cref="CredentialKinds"/> names it.</summary>
    public const string CredentialHeader = "X-Test-Credential";

    /// <summary>The header that carries the caller's permissions, comma-separated.</summary>
    public const string PermissionsHeader = "X-Test-Permissions";

    /// <summary>The header that carries the tenant ids the caller's tenant details reach, comma-separated; absent for none.</summary>
    public const string TenantsHeader = "X-Test-Tenant-Details";

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(PermissionsHeader, out var permissions) || !Request.Headers.TryGetValue(CredentialHeader, out var credential))
            return Task.FromResult(AuthenticateResult.NoResult());

        var kind = CredentialKinds.ByName(credential.ToString());
        if (ReferenceEquals(kind, CredentialKinds.NotFound))
            return Task.FromResult(AuthenticateResult.Fail($"'{credential}' is not a kind of credential FDW declares"));

        var claims = permissions.ToString().Split(',').Select(permission => new Claim("perm", permission.Trim())).ToList();
        if (Request.Headers.TryGetValue(TenantsHeader, out var tenants))
        {
            claims.AddRange(AuthorizationDetailClaims.Claims(
                [.. tenants.ToString().Split(',').Select(tenant => new AuthorizationDetail(AuthorizationDetailTypes.tenant.Name, [], [], [], [tenant.Trim()], []))]));
        }

        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, kind.SchemePrefix + Name)), Name)));
    }
}
