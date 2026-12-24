using System.Security.Claims;
using Fdw.Claims.Abstractions;
using FdwReferenceEtlJobs.Endpoints;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// The tenant a triggered run belongs to (FDW-6625, FDW-6977): the caller's own tenant, the token's <c>tenantId</c> claim, wins over the one the request names, so a person of another tenant who names a
/// tenant T in the request still runs in their own; only a caller whose token states none (the scheduler, which dispatches for every tenant's schedules), or an empty one, runs in the tenant the request names.
/// </summary>
public sealed class TriggerTenantTests
{
    private static readonly Guid Own = Guid.Parse("22222222-0000-0000-0000-000000000002");
    private static readonly Guid Named = Guid.Parse("33333333-0000-0000-0000-000000000003");

    private static ClaimsPrincipal Caller(string? tenantClaim)
    {
        var claims = new List<Claim> { new("sub", "caller") };
        if (tenantClaim is not null)
            claims.Add(new Claim(ClaimDefinitions.tenantId.Name, tenantClaim));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ATokenThatStatesATenantRunsInItWhateverTheRequestNames() =>
        TriggerTenant.For(Caller(Own.ToString("D")), Named).ShouldBe(Own);

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ATokenThatStatesATenantAndARequestThatNamesNoneRunInTheTokens() =>
        TriggerTenant.For(Caller(Own.ToString("D")), null).ShouldBe(Own);

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ATokenThatStatesNoTenantTakesTheOneTheRequestNames() =>
        TriggerTenant.For(Caller(null), Named).ShouldBe(Named);

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void AnEmptyTenantClaimCountsAsNoneAndTakesTheOneTheRequestNames() =>
        TriggerTenant.For(Caller(Guid.Empty.ToString("D")), Named).ShouldBe(Named);

    // FDW-7989: a relayed empty tenant is no tenant, so the run is refused for having none (OPERATIONS-21004) and is never recorded with the empty tenant.
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ARequestThatNamesTheEmptyTenantNamesNone()
    {
        TriggerTenant.For(Caller(null), Guid.Empty).ShouldBeNull();
        TriggerTenant.For(Caller(Guid.Empty.ToString("D")), Guid.Empty).ShouldBeNull();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ATokenThatStatesNoTenantAndARequestThatNamesNoneHasNoTenant() =>
        TriggerTenant.For(Caller(null), null).ShouldBeNull();
}
