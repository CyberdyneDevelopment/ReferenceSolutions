using FastEndpoints;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Etl.Abstractions.Execution;
using FdwReferencePipelines.Endpoints;
using FdwReferencePipelines.Endpoints.PipelineEndpointOptions;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceEtl.Endpoints.Tests;

/// <summary>
/// The route that follows a run at the ETL host (FDW-6140): <c>GET /pipeline-runs/{ExecutionId}/stream</c>, under <c>pipelines:read</c>, named by an option of the pipeline endpoint collection so the host maps it
/// (the same rule as <see cref="EveryEndpointIsNamedByAnOptionTests"/>, stated here for this one).
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class FollowPipelineRunRouteTests() : FastEndpointsUnitTests(typeof(FollowPipelineRunEndpoint))
{
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public void FollowingIsAGetUnderThePipelineReadPermissionAtTheRunsStreamRoute()
    {
        var endpoint = Factory.Create<FollowPipelineRunEndpoint>(
            new Mock<IRunStream>().Object, new Mock<IAuthenticationContextAccessor>().Object, NullLogger<FollowPipelineRunEndpoint>.Instance);

        endpoint.Definition.Routes.ShouldContain("/pipeline-runs/{ExecutionId}/stream");
        endpoint.Definition.Verbs.ShouldContain("GET");
        endpoint.Definition.PreBuiltUserPolicies.ShouldNotBeNull().ShouldContain("pipelines:read");
    }
}
