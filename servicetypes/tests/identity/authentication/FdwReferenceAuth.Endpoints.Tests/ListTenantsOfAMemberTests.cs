using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Fdw.Claims.Abstractions;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Multitenancy.Endpoints;
using Fdw.Services.Multitenancy.Logging;
using Fdw.Services.Users.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace FdwReferenceAuth.Endpoints.Tests;

/// <summary>
/// The companies a person may switch into (FDW-9987): a company deleted while the person was a member of it is left out, where it used to fail the whole list;
/// a company that could not be read still fails it.
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
[Trait("Category", "Security")]
public sealed class ListTenantsOfAMemberTests() : FastEndpointsUnitTests(typeof(ListTenantsEndpoint))
{
    private static readonly Guid Person = Guid.Parse("99870000-0000-0000-0000-0000000000a1");
    private static readonly Guid Working = Guid.Parse("99870000-0000-0000-0000-0000000000b1");
    private static readonly Guid Other = Guid.Parse("99870000-0000-0000-0000-0000000000b2");

    private static ListTenantsEndpoint Endpoint(IGenericResult<ITenant> other)
    {
        var tenants = new Mock<ITenantProvider>();
        tenants.Setup(t => t.Get(Working, It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<ITenant>.Success(Tenant(Working, true)));
        tenants.Setup(t => t.Get(Other, It.IsAny<CancellationToken>())).ReturnsAsync(other);
        var held = new Mock<IUserTenantsHeld>();
        held.Setup(h => h.Get(Person, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<HeldTenant>>.Success([new HeldTenant(Other, false, null), new HeldTenant(Working, true, null)]));
        return Factory.Create<ListTenantsEndpoint>(
            (DefaultHttpContext ctx) => ctx.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimDefinitions.sub.Name, Person.ToString())], "test")),
            tenants.Object, Mock.Of<ISystemRoleConfiguration>(), held.Object, NullLogger<ListTenantsEndpoint>.Instance);
    }

    private static ITenant Tenant(Guid id, bool selectable)
    {
        var tenant = new Mock<ITenant>();
        tenant.SetupGet(t => t.Id).Returns(id);
        tenant.SetupGet(t => t.Slug).Returns("working");
        tenant.SetupGet(t => t.DisplayName).Returns("Working");
        tenant.SetupGet(t => t.IsActive).Returns(true);
        tenant.SetupGet(t => t.IsSelectable).Returns(selectable);
        tenant.SetupGet(t => t.Theme).Returns(new Mock<ITenantTheme>().Object);
        tenant.SetupGet(t => t.AvailableRoles).Returns(["Admin"]);
        return tenant.Object;
    }

    [Fact]
    [Trait("Priority", "P0")]
    public async Task ADeletedCompanyIsLeftOutAndTheOthersAreListed()
    {
        var endpoint = Endpoint(GenericResult<ITenant>.Failure(TenantLookupLog.TenantNotFound(NullLogger.Instance, Other)));

        await endpoint.HandleAsync(new ListTenantsRequest(), TestContext.Current.CancellationToken);

        var listed = endpoint.Response.ShouldHaveSingleItem();
        listed.Id.ShouldBe(Working);
        listed.IsDefault.ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P0")]
    public async Task ACompanyThatCannotBeReadFailsTheListInsteadOfBeingLeftOut()
    {
        var endpoint = Endpoint(GenericResult<ITenant>.Failure(TenantLookupLog.TenantDetailReadFailed(NullLogger.Instance, "TenantRoles", "the store is down")));

        await endpoint.HandleAsync(new ListTenantsRequest(), TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBeGreaterThanOrEqualTo(500);
    }

    [Fact]
    [Trait("Priority", "P1")]
    public async Task ATenantOfThePlatformIsNotACompanyToSwitchInto()
    {
        var endpoint = Endpoint(GenericResult<ITenant>.Success(Tenant(Other, false)));

        await endpoint.HandleAsync(new ListTenantsRequest(), TestContext.Current.CancellationToken);

        endpoint.Response.ShouldHaveSingleItem().Id.ShouldBe(Working);
    }
}
