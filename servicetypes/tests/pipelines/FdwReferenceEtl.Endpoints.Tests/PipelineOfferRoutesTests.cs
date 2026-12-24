using FastEndpoints;
using Fdw.Services.Etl.Abstractions.Execution;
using FdwReferencePipelines.Endpoints;
using FdwReferencePipelines.Endpoints.PipelineEndpointOptions;
using Microsoft.Extensions.Logging.Abstractions;
using Fdw.Services.Users;
using Microsoft.AspNetCore.Authorization;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// The three routes of the offers of a pipeline at the ETL host (FDW-6135): <c>GET</c> lists, <c>POST</c> adds and <c>DELETE</c> removes, at <c>/pipelines/{PipelineId}/offers</c>, all gated by
/// <c>pipelines:offer</c>, a permission of its own so a deployment can give offering to other people than starting and cancelling runs. Each is named by an option of the pipeline endpoint
/// collection, so the host maps it (the same rule as <see cref="EveryEndpointIsNamedByAnOptionTests"/>, stated here for these three).
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class PipelineOfferRoutesTests() : FastEndpointsUnitTests(typeof(ListPipelineOffersEndpoint), typeof(AddPipelineOfferEndpoint), typeof(RemovePipelineOfferEndpoint))
{
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public void ListingIsAGetOfItsOwnPermissionUnderThePipeline()
    {
        var endpoint = Factory.Create<ListPipelineOffersEndpoint>(
            new Mock<IPipelineOfferService>().Object, new Mock<IUserConfigurationProvider>().Object, new Mock<IAuthorizationService>().Object, NullLogger<ListPipelineOffersEndpoint>.Instance);

        endpoint.Definition.Routes.ShouldContain("/pipelines/{PipelineId}/offers");
        endpoint.Definition.Verbs.ShouldContain("GET");
        endpoint.Definition.PreBuiltUserPolicies.ShouldNotBeNull().ShouldContain("pipelines:offer");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public void AddingIsAPostOfItsOwnPermissionUnderThePipeline()
    {
        var endpoint = Factory.Create<AddPipelineOfferEndpoint>(new Mock<IPipelineOfferService>().Object, NullLogger<AddPipelineOfferEndpoint>.Instance);

        endpoint.Definition.Routes.ShouldContain("/pipelines/{PipelineId}/offers");
        endpoint.Definition.Verbs.ShouldContain("POST");
        endpoint.Definition.PreBuiltUserPolicies.ShouldNotBeNull().ShouldContain("pipelines:offer");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public void RemovingIsADeleteOfItsOwnPermissionAtTheOffer()
    {
        var endpoint = Factory.Create<RemovePipelineOfferEndpoint>(new Mock<IPipelineOfferService>().Object, NullLogger<RemovePipelineOfferEndpoint>.Instance);

        endpoint.Definition.Routes.ShouldContain("/pipelines/{PipelineId}/offers/{OfferId}");
        endpoint.Definition.Verbs.ShouldContain("DELETE");
        endpoint.Definition.PreBuiltUserPolicies.ShouldNotBeNull().ShouldContain("pipelines:offer");
    }
}
