using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Etl.Abstractions.AnswerRequests;
using Fdw.Services.Pipelines.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// Lists the signed-in person's open answer requests (FDW-6142). Inherits the route, the <c>pipelines:answer</c> policy and the caller and tenant handling from the Tier 2 base.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListAnswerRequestsEndpoint : ListAnswerRequestsEndpointBase
{
    /// <inheritdoc />
    public ListAnswerRequestsEndpoint(IAnswerRequests requests, ILogger<ListAnswerRequestsEndpoint> logger)
        : base(logger, requests)
    {
    }
}
