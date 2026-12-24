using FastEndpoints;
using Fdw.Services.Etl.Abstractions.AnswerRequests;
using Fdw.Services.Pipelines.Endpoints;
using FdwReferencePipelines.Endpoints;
using FdwReferencePipelines.Endpoints.PipelineEndpointOptions;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// The two routes of the answer requests at the ETL host (FDW-6142): <c>GET /answer-requests</c> lists the signed-in person's open requests and <c>POST /answer-requests/{Id}/answer</c> answers one, both gated by
/// <c>pipelines:answer</c>, a permission of its own so a deployment gives it to the people who are asked. Each is served by an option of the pipeline endpoint collection, so the host maps it, and neither is an agent
/// tool: an answer is a person's, and a tool the run could call would answer for them. What an answer states is the request and its text and nothing else.
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class AnswerRequestRoutesTests() : FastEndpointsUnitTests(typeof(ListAnswerRequestsEndpoint), typeof(SubmitAnswerEndpoint))
{
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public void ListingIsAGetOfItsOwnPermissionAtTheAnswerRequestsRoute()
    {
        var endpoint = Factory.Create<ListAnswerRequestsEndpoint>(new Mock<IAnswerRequests>().Object, NullLogger<ListAnswerRequestsEndpoint>.Instance);

        endpoint.Definition.Routes.ShouldContain("/answer-requests");
        endpoint.Definition.Verbs.ShouldContain("GET");
        endpoint.Definition.PreBuiltUserPolicies.ShouldNotBeNull().ShouldContain("pipelines:answer");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public void AnsweringIsAPostOfItsOwnPermissionAtTheRequestsAnswerRoute()
    {
        var endpoint = Factory.Create<SubmitAnswerEndpoint>(new Mock<IAnswerRequests>().Object, NullLogger<SubmitAnswerEndpoint>.Instance);

        endpoint.Definition.Routes.ShouldContain("/answer-requests/{Id}/answer");
        endpoint.Definition.Verbs.ShouldContain("POST");
        endpoint.Definition.PreBuiltUserPolicies.ShouldNotBeNull().ShouldContain("pipelines:answer");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void AnAnswerRequestStatesTheRequestAndTheTextAndNothingTheClientCouldUseToChangeWhatWasKept()
    {
        typeof(SubmitAnswerRequest).GetProperties().Select(property => property.Name).Order(StringComparer.Ordinal).ShouldBe(["Answer", "Id"]);
        typeof(AnswerRequestResponse).GetProperties().Select(property => property.Name).ShouldNotContain(name => name.Contains("Argument", StringComparison.Ordinal) || name.Contains("Role", StringComparison.Ordinal) || name.Contains("Person", StringComparison.Ordinal));
    }
}
