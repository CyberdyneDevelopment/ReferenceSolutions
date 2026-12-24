using System.Security.Claims;
using System.Text.Encodings.Web;
using Fdw.Claims.Abstractions;
using Fdw.Services.Authentication.Authorization;
using Fdw.Web.RestEndpoints.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FdwReferenceAuth.Endpoints.Tests.Steps;

/// <summary>
/// Authenticates an API key carrying the permissions in one header and a tenant authorization detail for each tenant id in another, each detail one
/// <c>authorization_details</c> claim as a principal read from a bearer token carries it (FDW's <see cref="AuthorizationDetailClaims"/>). No
/// permissions header, no identity.
/// </summary>
public sealed class DetailsHeaderScheme(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>The scheme's name.</summary>
    public const string Name = "TargetChecks";

    /// <summary>The header that carries the caller's permissions, comma-separated.</summary>
    public const string PermissionsHeader = "X-Test-Permissions";

    /// <summary>The header that carries the tenant ids the caller's tenant details reach, comma-separated; absent for none.</summary>
    public const string TenantsHeader = "X-Test-Tenant-Details";

    /// <inheritdoc />
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(PermissionsHeader, out var permissions))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = permissions.ToString().Split(',').Select(permission => new Claim("perm", permission.Trim())).ToList();
        if (Request.Headers.TryGetValue(TenantsHeader, out var tenants))
        {
            claims.AddRange(AuthorizationDetailClaims.Claims(
                [.. tenants.ToString().Split(',').Select(tenant => new AuthorizationDetail(AuthorizationDetailTypes.tenant.Name, [], [], [], [tenant.Trim()], []))]));
        }

        // The identity is an API key's (FDW-9787): its authentication type starts with that kind's scheme prefix, so FDW's target check judges the
        // caller by the details it carries. An identity of no kind FDW declares would be refused before its details were read.
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, CredentialKinds.ApiKey.SchemePrefix + Name)), Name)));
    }
}
