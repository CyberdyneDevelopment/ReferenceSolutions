using Fdw.Services.Authorization.Abstractions;
using Fdw.Services.Authorization.Configuration;
using System.Collections.Generic;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Fdw.Claims.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Authentication.Authorization;
using Fdw.Services.Authorization;
using Fdw.Services.Users;
using Fdw.Services.Users.Abstractions;
using Fdw.Services.Users.Configuration;
using Fdw.Services.Users.Endpoints;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Fdw.Results;

namespace FdwReferenceAuth.Endpoints;

/// <summary>
/// Endpoint to get the current authenticated user's information.
/// </summary>
[ExcludeFromCodeCoverage]
public class GetMeEndpoint : EndpointWithoutRequest<GetMeResponse>
{
    private readonly IUserConfigurationProvider _userProvider;
    private readonly IUserRolesHeld _userRolesHeld;
    private readonly IRoleConfigurationProvider _roleProvider;
    private readonly IUserTenantsHeld _userTenantsHeld;
    private readonly IAuthenticationContextAccessor _authContextAccessor;
    private readonly ILogger<GetMeEndpoint> _logger;

    /// <inheritdoc />
    public GetMeEndpoint(
        IUserConfigurationProvider userProvider,
        IUserRolesHeld userRolesHeld,
        IRoleConfigurationProvider roleProvider,
        IUserTenantsHeld userTenantsHeld,
        IAuthenticationContextAccessor authContextAccessor,
        ILogger<GetMeEndpoint>? logger = null)
    {
        _userProvider = userProvider;
        _userRolesHeld = userRolesHeld;
        _roleProvider = roleProvider;
        _userTenantsHeld = userTenantsHeld;
        _authContextAccessor = authContextAccessor;
        _logger = logger ?? NullLogger<GetMeEndpoint>.Instance;
    }

    /// <inheritdoc />
    public override void Configure()
    {
        Get("/users/me");
        // Why: API-60 — even "self" reads require a permission. A user with literally zero
        // permissions cannot read its own profile (a no-perms account is non-functional).
        Policies("users:read");
        Summary(s =>
        {
            s.Summary = "Get current user";
            s.Description = "Returns information about the currently authenticated user including their roles and tenant access.";
        });
    }

    /// <inheritdoc />
    public override async Task HandleAsync(CancellationToken ct)
    {
        // Why: OpenIddict bakes the user's identity into the JWT 'sub' claim as the user's GUID Id,
        // not a username, and emits no name claim — so User.Identity.Name is always null here and the
        // old GetUser(username) lookup could never resolve the caller (every /me, including admin's,
        // returned 401/NotFound). The caller's id is its 'sub' claim, read in one place (CallerClaims,
        // FDW-3580), and the user is looked up by that Id.
        if (!CallerClaims.TryGetUserId(User, out var userId))
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(GenericResult.Failure(FdwReferenceAuthAnswerLog.GetMeNotSignedIn(_logger)), HttpContext)).ConfigureAwait(false);
            return;
        }

        var userResult = await _userProvider.Get(userId, ct).ConfigureAwait(false);
        if (!userResult.IsSuccess)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(userResult, HttpContext)).ConfigureAwait(false);
            return;
        }

        if (userResult.Value is null)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(GenericResult.Failure(FdwReferenceAuthAnswerLog.GetMeUserNotFound(_logger)), HttpContext)).ConfigureAwait(false);
            return;
        }

        var user = userResult.Value;

        // Which assignments are this user's is IUserRolesHeld's to say: it reads only this user's rows, so the cost
        // does not grow with the number of users (FDW-2676).
        var assignments = await _userRolesHeld.Get(userId, ct).ConfigureAwait(false);
        if (assignments.IsFailure)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(assignments, HttpContext)).ConfigureAwait(false);
            return;
        }

        if (assignments.Value is null)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(GenericResult.Failure(FdwReferenceAuthAnswerLog.GetMeAssignmentsReturnedNothing(_logger)), HttpContext)).ConfigureAwait(false);
            return;
        }

        // Each assignment names its role by the role's domain id; the Role domain reads that row and
        // hands back the implementation with the role's name stamped on it.
        var roleNames = new List<string>(assignments.Value.Count);
        foreach (var assignment in assignments.Value)
        {
            // A missing or unreadable role is a broken assignment, not an empty answer, so both a
            // failed read and a genuinely absent row are reported rather than skipped. An absent role is
            // one deleted while the assignment stayed (FDW-5222): a conflict in the data, answered 409.
            var roleResult = await _roleProvider.Get(assignment.RoleId, ct).ConfigureAwait(false);
            if (roleResult.IsFailure)
            {
                await Send.ResultAsync(ResultHttpStatusMapper.Answer(roleResult, HttpContext)).ConfigureAwait(false);
                return;
            }

            if (roleResult.Value is null)
            {
                await Send.ResultAsync(ResultHttpStatusMapper.Answer(GenericResult.Failure(FdwReferenceAuthAnswerLog.GetMeAssignedRoleMissing(_logger, assignment.RoleId.ToString("D"))), HttpContext)).ConfigureAwait(false);
                return;
            }

            roleNames.Add(roleResult.Value.Name);
        }

        // TenantId/Permissions come from the caller's own established authentication context --
        // the same claims baked into the token at login -- not a second DB round-trip.
        var authContext = _authContextAccessor.Current;

        var membershipsResult = await _userTenantsHeld.Get(userId, ct).ConfigureAwait(false);
        if (membershipsResult.IsFailure)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(membershipsResult, HttpContext)).ConfigureAwait(false);
            return;
        }

        if (membershipsResult.Value is null)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(GenericResult.Failure(FdwReferenceAuthAnswerLog.GetMeMembershipsReturnedNothing(_logger)), HttpContext)).ConfigureAwait(false);
            return;
        }

        var availableTenants = membershipsResult.Value.Select(m => m.TenantId).ToList();

        // From the caller's own credential and never from the user read above (FDW-8366): it says what this key or sign-in carries, its RFC
        // 9396 tenant detail since FDW-9652. Details that cannot be read, or that state more than one tenant, are answered as they fail.
        var served = ServedTenant.Of(User, _logger);
        if (served.IsFailure)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(served, HttpContext)).ConfigureAwait(false);
            return;
        }

        await Send.OkAsync(new GetMeResponse
        {
            Id = userId,
            Username = user.Name,
            Email = user.Email,
            // A session acting with a role holds that role alone (FDW-2282), so it is told that one, not the roles the person is assigned.
            Roles = User.FindFirst(ClaimDefinitions.actingRole.Name) is not null
                ? [.. User.FindAll(ClaimDefinitions.roles.Name).Select(claim => claim.Value)]
                : roleNames,
            Permissions = authContext?.Permissions.ToList() ?? [],
            TenantId = authContext?.ActiveTenantId,
            AvailableTenants = availableTenants,
            AudienceTenantId = served.Value,
            // The same rule the server authorises platform-admin actions by (FDW-903): a session
            // console has no token to read globalTenant from, so it is told.
            IsPlatformAdmin = Resolve<ISystemRoleConfiguration>().IsPlatformAdmin(User),
        }, ct).ConfigureAwait(false);
    }
}
