using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Etl.Abstractions.AnswerRequests;
using Fdw.Services.Pipelines.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// Answers an answer request and starts its continuation once (FDW-6142). Inherits the route, the <c>pipelines:answer</c> policy and the caller and tenant handling from the Tier 2 base.
/// </summary>
[ExcludeFromCodeCoverage]
public class SubmitAnswerEndpoint : SubmitAnswerEndpointBase
{
    /// <inheritdoc />
    public SubmitAnswerEndpoint(IAnswerRequests requests, ILogger<SubmitAnswerEndpoint> logger)
        : base(logger, requests)
    {
    }
}
