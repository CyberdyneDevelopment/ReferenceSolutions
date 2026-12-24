using System.Diagnostics.CodeAnalysis;
using System;
using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceAuth.Endpoints.Logging;

/// <summary>
/// MessageLogging definitions for Tenant operations.
/// EventId range: 8600-8649
/// </summary>
[ExcludeFromCodeCoverage]
[MessageLoggingTypeCode("FDW")]
public static partial class TenantLog
{
    // ═══════════════════════════════════════════════════════════════════════════
    // Access control operations (8600-8619)
    // ═══════════════════════════════════════════════════════════════════════════

    [MessageLogging(EventId = 8600, Level = LogLevel.Debug, Message = "Filtering query by tenant '{tenantId}'")]
    public static partial IGenericMessage FilteringByTenant(ILogger logger, Guid tenantId);

    [MessageLogging(EventId = 8601, Level = LogLevel.Debug, Message = "System admin bypassing tenant filter for query")]
    public static partial IGenericMessage AdminBypassingTenantFilter(ILogger logger);

    [MessageLogging(EventId = 8602, Level = LogLevel.Warning, Message = "Access denied: User '{username}' attempted to access resource in tenant '{tenantId}'")]
    public static partial IGenericMessage TenantAccessDenied(ILogger logger, string username, Guid tenantId);

    [MessageLogging(EventId = 8603, Level = LogLevel.Warning, Message = "No tenant context available for request")]
    public static partial IGenericMessage NoTenantContext(ILogger logger);

    [MessageLogging(EventId = 8604, Level = LogLevel.Information, Message = "Creating resource for tenant '{tenantId}'")]
    public static partial IGenericMessage CreatingResourceForTenant(ILogger logger, Guid tenantId);

    [MessageLogging(EventId = 8605, Level = LogLevel.Information, Message = "Creating system resource (no tenant)")]
    public static partial IGenericMessage CreatingSystemResource(ILogger logger);

    // ═══════════════════════════════════════════════════════════════════════════
    // Validation operations (8620-8639)
    // ═══════════════════════════════════════════════════════════════════════════

    [MessageLogging(EventId = 8620, Level = LogLevel.Warning, Message = "Resource '{resourceName}' belongs to different tenant '{resourceTenantId}', current tenant is '{currentTenantId}'")]
    public static partial IGenericMessage TenantMismatch(ILogger logger, string resourceName, Guid resourceTenantId, Guid currentTenantId);

    [MessageLogging(EventId = 8621, Level = LogLevel.Warning, Message = "Cannot modify system resource '{resourceName}' without admin privileges")]
    public static partial IGenericMessage SystemResourceModificationDenied(ILogger logger, string resourceName);

    // ═══════════════════════════════════════════════════════════════════════════
    // Tenant management operations (8630-8639)
    // ═══════════════════════════════════════════════════════════════════════════

    [MessageLogging(EventId = 8630, Level = LogLevel.Information, Message = "User '{userId}' listing tenants (Admin: {isAdmin}, IncludeInactive: {includeInactive})")]
    public static partial IGenericMessage ListingTenants(ILogger logger, string userId, bool isAdmin, bool includeInactive);

    [MessageLogging(EventId = 8631, Level = LogLevel.Warning, Message = "Failed to get tenants: {message}")]
    public static partial IGenericMessage GetTenantsFailed(ILogger logger, string message);

    [MessageLogging(EventId = 8632, Level = LogLevel.Warning, Message = "User '{userId}' denied access to tenant '{tenantId}'")]
    public static partial IGenericMessage UserTenantAccessDenied(ILogger logger, string userId, Guid tenantId);

    [MessageLogging(EventId = 8633, Level = LogLevel.Warning, Message = "User '{userId}' denied tenant switch to '{tenantId}'")]
    public static partial IGenericMessage TenantSwitchDenied(ILogger logger, string userId, Guid tenantId);

    [MessageLogging(EventId = 8634, Level = LogLevel.Information, Message = "User '{userId}' switched to tenant '{tenantId}'")]
    public static partial IGenericMessage TenantSwitched(ILogger logger, string userId, Guid tenantId);

    [MessageLogging(EventId = 8635, Level = LogLevel.Error, Message = "JWT configuration not found — cannot generate tenant switch token")]
    public static partial IGenericMessage JwtConfigurationNotFound(ILogger logger);

    // Why: EventId 8636 reserved for TenantSwitchNotSupported — tenant-scoped tokens require
    // a new /connect/token request from the client; the server cannot mint them externally
    // with OpenIddict RS256 tokens (no hand-mint path exists post auth-cutover).
    [MessageLogging(EventId = 8636, Level = LogLevel.Warning, Message = "Tenant switch token mint not supported post auth-cutover: user '{userId}' tenant '{tenantId}' — client must re-authenticate via /connect/token")]
    public static partial IGenericMessage TenantSwitchNotSupported(ILogger logger, string userId, Guid tenantId);

    // Why 108637: a refusal answers 403, which is category 10, so the id keeps its 8637 and takes the category prefix. The caller is told only that the tenant is not one they belong to, never whether it exists.
    [MessageLogging(EventId = 108637, Level = LogLevel.Warning, Message = "User '{userId}' is not a member of tenant '{tenantId}'; cannot set as default",
        ClientMessage = "You can only choose a tenant you belong to")]
    public static partial IGenericMessage SetDefaultTenantNotMember(ILogger logger, string userId, Guid tenantId);

    [MessageLogging(EventId = 108643, Level = LogLevel.Warning, Message = "User '{userId}' belongs to tenant '{tenantId}', which is not selectable; cannot set as default",
        ClientMessage = "This tenant cannot be your landing tenant")]
    public static partial IGenericMessage SetDefaultTenantNotSelectable(ILogger logger, string userId, Guid tenantId);

    // Why 108644: a refusal answers 403 (category 10). One message for an unknown organization, another company's, a deleted one and one the person holds no access in, so the answer never says whether an organization id exists (FDW-2938, as FDW-2892 and FDW-2887).
    [MessageLogging(EventId = 108644, Level = LogLevel.Warning, Message = "User '{userId}' may not choose organization '{organizationId}' as their default",
        ClientMessage = "You can only choose a department you hold access in")]
    public static partial IGenericMessage SetDefaultOrganizationNotHeld(ILogger logger, string userId, Guid organizationId);

    // The person acts in this company but holds no membership row in it (a member of the global tenant acting elsewhere), so there is nowhere to keep a default.
    [MessageLogging(EventId = 108645, Level = LogLevel.Warning, Message = "User '{userId}' holds no membership in tenant '{tenantId}', so a default organization cannot be kept",
        ClientMessage = "You are not a member of this company, so a default department cannot be kept for you")]
    public static partial IGenericMessage DefaultOrganizationNoMembership(ILogger logger, string userId, Guid tenantId);

    [MessageLogging(EventId = 8643, Level = LogLevel.Information, Message = "User '{userId}' set organization '{organizationId}' as their default in tenant '{tenantId}'")]
    public static partial IGenericMessage DefaultOrganizationSet(ILogger logger, string userId, Guid organizationId, Guid tenantId);

    [MessageLogging(EventId = 8644, Level = LogLevel.Information, Message = "User '{userId}' cleared their default organization in tenant '{tenantId}'")]
    public static partial IGenericMessage DefaultOrganizationCleared(ILogger logger, string userId, Guid tenantId);

    [MessageLogging(EventId = 78645, Level = LogLevel.Error, Message = "The default organization of user '{userId}' in tenant '{tenantId}' could not be saved: {reason}")]
    public static partial IGenericMessage DefaultOrganizationNotSaved(ILogger logger, string userId, Guid tenantId, string? reason);

    [MessageLogging(EventId = 78646, Level = LogLevel.Error, Message = "The change to the default organization of user '{userId}' in tenant '{tenantId}' was saved but could not be recorded in the administrative audit: {reason}")]
    public static partial IGenericMessage DefaultOrganizationNotAudited(ILogger logger, string userId, Guid tenantId, string? reason);

    [MessageLogging(EventId = 8638, Level = LogLevel.Error, Message = "Failed to set default tenant '{tenantId}' for user '{userId}'")]
    public static partial IGenericMessage SetDefaultTenantFailed(ILogger logger, Exception ex, string userId, Guid tenantId);

    [MessageLogging(EventId = 8639, Level = LogLevel.Information, Message = "User '{userId}' set tenant '{tenantId}' as default")]
    public static partial IGenericMessage DefaultTenantSet(ILogger logger, string userId, Guid tenantId);

    [MessageLogging(EventId = 90002, Level = LogLevel.Error, Message = "The TenantSwitch flow did not issue a token for user '{userId}' and tenant '{tenantId}': {reason}", ClientMessage = "The TenantSwitch flow did not issue a token for user '{userId}' and tenant", TypeCode = new[] { 'T', 'E', 'N', 'A', 'N', 'T' })]
    public static partial IGenericMessage TenantSwitchNotIssued(ILogger logger, string userId, Guid tenantId, string reason);

    [MessageLogging(EventId = 8641, Level = LogLevel.Information, Message = "Reading the memberships of user '{idOrName}' for an administrator")]
    public static partial IGenericMessage ListingUserMemberships(ILogger logger, string idOrName);

    [MessageLogging(EventId = 8642, Level = LogLevel.Warning, Message = "The caller does not administer user '{idOrName}', so their memberships are not read")]
    public static partial IGenericMessage UserMembershipsNotAdministered(ILogger logger, string idOrName);

    /// <summary>Logs that User memberships was not found, or is not visible to the caller.</summary>
    [MessageLogging(EventId = 30001, Level = LogLevel.Warning, Message = "User memberships was not found, or is not visible to the caller", ClientMessage = "User memberships was not found", TypeCode = new[] { 'T', 'E', 'N', 'A', 'N', 'T' })]
    public static partial IGenericMessage GetUserMembershipsUsermembershipsNotFound(ILogger logger);

    /// <summary>Logs that The memberships read answered a success and no value.</summary>
    [MessageLogging(EventId = 90001, Level = LogLevel.Error, Message = "The memberships read answered a success and no value", ClientMessage = "The memberships could not be read", TypeCode = new[] { 'T', 'E', 'N', 'A', 'N', 'T' })]
    public static partial IGenericMessage SetDefaultTenantMembershipsReturnedNothing(ILogger logger);

    /// <summary>Logs that The request to clear default organization was refused: the caller is not signed in.</summary>
    [MessageLogging(EventId = 50001, Level = LogLevel.Warning, Message = "The request to clear default organization was refused: the caller is not signed in", ClientMessage = "You must be signed in to clear default organization", TypeCode = new[] { 'T', 'E', 'N', 'A', 'N', 'T' })]
    public static partial IGenericMessage ClearDefaultOrganizationNotSignedIn(ILogger logger);

    /// <summary>Logs that The request to get user memberships was refused: the caller is not allowed.</summary>
    [MessageLogging(EventId = 108646, Level = LogLevel.Warning, Message = "The request to get user memberships was refused: the caller is not allowed", ClientMessage = "You are not allowed to get user memberships")]
    public static partial IGenericMessage GetUserMembershipsForbidden(ILogger logger);

    /// <summary>Logs that The request to set default organization was refused: the caller is not signed in.</summary>
    [MessageLogging(EventId = 50002, Level = LogLevel.Warning, Message = "The request to set default organization was refused: the caller is not signed in", ClientMessage = "You must be signed in to set default organization", TypeCode = new[] { 'T', 'E', 'N', 'A', 'N', 'T' })]
    public static partial IGenericMessage SetDefaultOrganizationNotSignedIn(ILogger logger);

    /// <summary>Logs that The request to set default tenant was refused: the caller is not signed in.</summary>
    [MessageLogging(EventId = 50003, Level = LogLevel.Warning, Message = "The request to set default tenant was refused: the caller is not signed in", ClientMessage = "You must be signed in to set default tenant")]
    public static partial IGenericMessage SetDefaultTenantNotSignedIn(ILogger logger);
}
