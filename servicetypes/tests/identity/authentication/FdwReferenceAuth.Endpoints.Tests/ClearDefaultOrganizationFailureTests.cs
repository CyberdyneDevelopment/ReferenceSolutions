using System.Security.Claims;
using FastEndpoints;
using Fdw.Claims.Abstractions;
using Fdw.Messages;
using Fdw.Operations.Abstractions.Audit;
using Fdw.Results;
using Fdw.Services.Users;
using Fdw.Services.Users.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceAuth.Endpoints.Tests;

/// <summary>
/// Clearing a default organization when the store fails (FDW-10956): a save that fails answers the store's own failure, and an audit that fails after the
/// save answers the endpoint's, because the default is cleared already.
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
[Trait("Priority", "P1")]
[Trait("Category", "Api")]
public sealed class ClearDefaultOrganizationFailureTests() : FastEndpointsUnitTests(typeof(ClearDefaultOrganizationEndpoint))
{
    private static readonly Guid Person = Guid.Parse("10956000-0000-0000-0000-0000000000a1");
    private static readonly Guid Company = Guid.Parse("10956000-0000-0000-0000-0000000000b1");

    private static ClearDefaultOrganizationEndpoint Endpoint(IGenericResult saved, IGenericResult audited)
    {
        var memberships = new Mock<IUserTenantConfigurationProvider>();
        memberships.Setup(m => m.Find(It.IsAny<Func<IUserTenantImplementationConfiguration, bool>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<IUserTenantImplementationConfiguration>>.Success([Mock.Of<IUserTenantImplementationConfiguration>()]));
        memberships.Setup(m => m.Update(
                It.IsAny<IUserTenantImplementationConfiguration>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(saved);
        var audit = new Mock<IAdministrativeAudit>();
        audit.Setup(a => a.Record(It.IsAny<AdministrativeChangeEntry>(), It.IsAny<CancellationToken>())).ReturnsAsync(audited);
        return Factory.Create<ClearDefaultOrganizationEndpoint>(
            (DefaultHttpContext ctx) => ctx.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, Person.ToString()), new Claim(ClaimDefinitions.tenantId.Name, Company.ToString())], "test")),
            memberships.Object, audit.Object, NullLogger<ClearDefaultOrganizationEndpoint>.Instance);
    }

    private static IGenericResult Failed(string code) => GenericResult.Failure(new GenericMessage(MessageSeverity.Error, "the store is down", code, "Test"));

    [Fact]
    public async Task ASaveThatFailsAnswersTheStoresStatus()
    {
        var endpoint = Endpoint(Failed("TEST-81010"), GenericResult.Success());

        await endpoint.HandleAsync(TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBe(503);
    }

    [Fact]
    public async Task AnAuditThatFailsAfterTheSaveAnswersTheEndpointsOwnStatus()
    {
        var endpoint = Endpoint(GenericResult.Success(), Failed("TEST-30001"));

        await endpoint.HandleAsync(TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBe(502);
    }
}
