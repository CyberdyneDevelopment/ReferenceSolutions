using FastEndpoints;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Etl.Execution.Claims;
using Fdw.Services.Users;
using FdwReferencePipelines.Endpoints;
using FdwReferencePipelines.Endpoints.PipelineEndpointOptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// The routes of the hold on a key at the ETL host (FDW-6939, FDW-8012): <c>POST /pipeline-keys/hold</c> places it and <c>DELETE /pipeline-keys/hold?key=</c> releases it, both gated by
/// <c>pipelines:hold</c>, a permission of its own so a deployment can give holding to other people than starting and cancelling runs, and <c>GET /pipeline-keys/holds</c> lists
/// the holds that stand under <c>pipelines:read</c>. Each has an option of the pipeline endpoint collection, so the host maps it (the same rule as
/// <see cref="EveryEndpointIsNamedByAnOptionTests"/>).
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class PipelineKeyHoldRoutesTests() : FastEndpointsUnitTests(typeof(PlacePipelineKeyHoldEndpoint), typeof(ReleasePipelineKeyHoldEndpoint), typeof(ListPipelineKeyHoldsEndpoint))
{
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public void PlacingIsAPostOfItsOwnPermissionAtTheHoldRoute()
    {
        var endpoint = Factory.Create<PlacePipelineKeyHoldEndpoint>(
            new Mock<IPipelineKeyHolds>().Object, new Mock<IAuthenticationContextAccessor>().Object, NullLogger<PlacePipelineKeyHoldEndpoint>.Instance);

        endpoint.Definition.Routes.ShouldBe(["/pipeline-keys/hold"]);
        endpoint.Definition.Verbs.ShouldContain("POST");
        endpoint.Definition.PreBuiltUserPolicies.ShouldNotBeNull().ShouldContain("pipelines:hold");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public void ReleasingIsADeleteOfItsOwnPermissionAtTheHoldRoute()
    {
        var endpoint = Factory.Create<ReleasePipelineKeyHoldEndpoint>(
            new Mock<IPipelineKeyHolds>().Object, new Mock<IAuthenticationContextAccessor>().Object, NullLogger<ReleasePipelineKeyHoldEndpoint>.Instance);

        endpoint.Definition.Routes.ShouldBe(["/pipeline-keys/hold"]);
        endpoint.Definition.Verbs.ShouldContain("DELETE");
        endpoint.Definition.PreBuiltUserPolicies.ShouldNotBeNull().ShouldContain("pipelines:hold");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public void ListingTheHoldsIsAGetOfTheReadPermission()
    {
        var endpoint = Factory.Create<ListPipelineKeyHoldsEndpoint>(
            new Mock<IPipelineKeyHolds>().Object, new Mock<IAuthenticationContextAccessor>().Object, new Mock<IUserConfigurationProvider>().Object, new Mock<IAuthorizationService>().Object, NullLogger<ListPipelineKeyHoldsEndpoint>.Instance);

        endpoint.Definition.Routes.ShouldContain("/pipeline-keys/holds");
        endpoint.Definition.Verbs.ShouldContain("GET");
        endpoint.Definition.PreBuiltUserPolicies.ShouldNotBeNull().ShouldContain("pipelines:read");
    }
}
