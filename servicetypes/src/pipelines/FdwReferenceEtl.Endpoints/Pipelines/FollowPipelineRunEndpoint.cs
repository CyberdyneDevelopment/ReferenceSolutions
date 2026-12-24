using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Pipelines.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// Follow a run (FDW-6140): the pieces of the run after the sequence the person last received. Inherits the route, the <c>pipelines:read</c> policy and the caller and tenant handling from the Tier 2 base.
/// </summary>
[ExcludeFromCodeCoverage]
public class FollowPipelineRunEndpoint : FollowPipelineRunEndpointBase
{
    /// <inheritdoc />
    public FollowPipelineRunEndpoint(IRunStream stream, IAuthenticationContextAccessor authentication, ILogger<FollowPipelineRunEndpoint> logger)
        : base(logger, stream, authentication)
    {
    }
}
