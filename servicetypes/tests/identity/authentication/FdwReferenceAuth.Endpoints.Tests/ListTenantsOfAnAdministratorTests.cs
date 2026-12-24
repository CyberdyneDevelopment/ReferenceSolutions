using System;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Fdw.Claims.Abstractions;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Multitenancy.Endpoints;
using Fdw.Services.Users.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace FdwReferenceAuth.Endpoints.Tests;

/// <summary>
/// The companies a platform administrator lists (FDW-9989): the screen that configures every company asks for the System companies too, each with its
/// implementation; a list for switching still leaves them out.
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
[Trait("Category", "Security")]
public sealed class ListTenantsOfAnAdministratorTests() : FastEndpointsUnitTests(typeof(ListTenantsEndpoint))
{
    private static readonly Guid Working = Guid.Parse("99890000-0000-0000-0000-0000000000b1");
    private static readonly Guid Platform = Guid.Parse("99890000-0000-0000-0000-0000000000b2");

    private static ListTenantsEndpoint Endpoint()
    {
        var tenants = new Mock<ITenantProvider>();
        tenants.Setup(t => t.Get(It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<System.Collections.Generic.IEnumerable<ITenant>>.Success(
                [Tenant(Working, "Normal", selectable: true, permanent: false), Tenant(Platform, "System", selectable: false, permanent: true)]));
        var roles = new Mock<ISystemRoleConfiguration>();
        roles.Setup(r => r.IsPlatformAdmin(It.IsAny<ClaimsPrincipal>())).Returns(true);
        return Factory.Create<ListTenantsEndpoint>(
            (DefaultHttpContext ctx) => ctx.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimDefinitions.sub.Name, Guid.NewGuid().ToString())], "test")),
            tenants.Object, roles.Object, Mock.Of<IUserTenantsHeld>(), NullLogger<ListTenantsEndpoint>.Instance);
    }

    private static ITenant Tenant(Guid id, string implementation, bool selectable, bool permanent)
    {
        var tenant = new Mock<ITenant>();
        tenant.SetupGet(t => t.Id).Returns(id);
        tenant.SetupGet(t => t.Slug).Returns(implementation.ToLowerInvariant());
        tenant.SetupGet(t => t.DisplayName).Returns(implementation);
        tenant.SetupGet(t => t.IsActive).Returns(true);
        tenant.SetupGet(t => t.IsSelectable).Returns(selectable);
        tenant.SetupGet(t => t.Implementation).Returns(implementation);
        tenant.SetupGet(t => t.IsPermanent).Returns(permanent);
        tenant.SetupGet(t => t.Theme).Returns(new Mock<ITenantTheme>().Object);
        tenant.SetupGet(t => t.AvailableRoles).Returns(["Admin"]);
        return tenant.Object;
    }

    [Fact]
    [Trait("Priority", "P0")]
    public async Task TheConfiguringListHoldsTheSystemCompanyWithItsImplementation()
    {
        var endpoint = Endpoint();

        await endpoint.HandleAsync(new ListTenantsRequest { IncludeUnselectable = true }, TestContext.Current.CancellationToken);

        endpoint.Response.Select(t => t.Id).ShouldBe([Working, Platform], ignoreOrder: true);
        var platform = endpoint.Response.Single(t => t.Id == Platform);
        platform.Implementation.ShouldBe("System");
        platform.IsPermanent.ShouldBeTrue();
        platform.IsSelectable.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    public async Task TheSwitchingListLeavesTheSystemCompanyOut()
    {
        var endpoint = Endpoint();

        await endpoint.HandleAsync(new ListTenantsRequest(), TestContext.Current.CancellationToken);

        endpoint.Response.ShouldHaveSingleItem().Id.ShouldBe(Working);
    }
}
