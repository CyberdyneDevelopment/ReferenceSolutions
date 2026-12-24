using Fdw.Services.Users.Configuration;
﻿using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Multitenancy.Endpoints;
using Fdw.Services.Users;
using Fdw.Services.Users.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceAuth.Endpoints;

/// <summary>
/// Endpoint to list all tenants the user has access to.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class ListTenantsEndpoint : ListTenantsEndpointBase
{
    private readonly IUserTenantsHeld _userTenantsHeld;
    private readonly ILogger<ListTenantsEndpoint> _logger;

    /// <inheritdoc />
    public ListTenantsEndpoint(ITenantProvider tenantProvider, ISystemRoleConfiguration systemRoleConfiguration, IUserTenantsHeld userTenantsHeld, ILogger<ListTenantsEndpoint>? logger)
        : base(logger ?? NullLogger<ListTenantsEndpoint>.Instance, tenantProvider, systemRoleConfiguration) {
        _userTenantsHeld = userTenantsHeld;
        _logger = logger ?? NullLogger<ListTenantsEndpoint>.Instance;
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
#if DEVELOP
        AllowAnonymous();
#else
        Policies("tenants:read");
#endif
        Tags("Tenants");
    }

    /// <inheritdoc />
    protected override async Task<IGenericResult<IEnumerable<ITenant>>> GetTenants(
        string? userId,
        bool isAdmin,
        ListTenantsRequest request,
        CancellationToken ct)
    {
        if (isAdmin)
        {
            var allResult = await TenantProvider.Get(ct).ConfigureAwait(false);
            // Why filtered here rather than in ITenantProvider: Get answers every tenant, which other callers legitimately want. Whether a tenant is
            // active and whether people switch into it are this list's concern. A list for switching leaves out the platform's own tenants (System), never
            // a place anyone operates "as", admin included; the console's screen that configures every tenant asks for them (FDW-9989).
            return allResult.IsSuccess && allResult.Value is not null
                ? GenericResult<IEnumerable<ITenant>>.Success(allResult.Value
                    .Where(t => (request.IncludeUnselectable || t.IsSelectable) && (request.IncludeInactive || t.IsActive)))
                : allResult;
        }

        if (string.IsNullOrEmpty(userId) || !Guid.TryParse(userId, out var userGuid))
        {
            return GenericResult<IEnumerable<ITenant>>.Success(Array.Empty<ITenant>());
        }

        // The user's memberships, read by the user's id (FDW-2715), then each tenant they name.
        var memberships = await _userTenantsHeld.Get(userGuid, ct).ConfigureAwait(false);
        if (!memberships.IsSuccess || memberships.Value is null)
        {
            // Why: Fail-loud — a store failure should surface, not silently return an empty list.
            return memberships.ToNewResult<IEnumerable<ITenant>>();
        }

        var tenants = new List<ITenant>(memberships.Value.Count);
        foreach (var membership in memberships.Value)
        {
            var tenantResult = await TenantProvider.Get(membership.TenantId, ct).ConfigureAwait(false);
            // A failed read is passed on; only a tenant that genuinely no longer exists is skipped. The provider answers that one with a failure of the
            // Missing category, so a member of one deleted tenant still gets the list of the others (FDW-9987).
            if (FailureCategory.IsMissing(tenantResult))
                continue;
            if (!tenantResult.IsSuccess || tenantResult.Value is not { } tenant)
                return tenantResult.ToNewResult<IEnumerable<ITenant>>();
            if (!request.IncludeInactive && !tenant.IsActive)
                continue;
            // Structural sentinel tenants (default, system) never appear in a switch list,
            // even when the caller happens to hold a membership row in one (e.g. the
            // default-tenant safety-net membership seeded for every user).
            if (!tenant.IsSelectable)
                continue;
            tenants.Add(tenant);
        }
        return GenericResult<IEnumerable<ITenant>>.Success(tenants);
    }

    /// <inheritdoc />
    protected override async Task<Guid?> GetDefaultTenantId(string userId, CancellationToken ct)
    {
        if (!Guid.TryParse(userId, out var userGuid))
            return null;

        // Why null on a failed read: the base declares Task<Guid?>, so a failure has nowhere to go. That
        // base should return a result instead; until it does, this is the one place a failure is absorbed.
        var result = await _userTenantsHeld.Get(userGuid, ct).ConfigureAwait(false);
        return result.IsSuccess && result.Value is { } held && held.FirstOrDefault(m => m.IsDefault) is { } membership ? membership.TenantId : null;
    }
}
