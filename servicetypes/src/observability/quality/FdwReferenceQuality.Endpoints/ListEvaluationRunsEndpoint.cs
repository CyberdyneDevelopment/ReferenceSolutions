using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Quality.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceQuality.Endpoints;

/// <summary>
/// Concrete endpoint that lists the recorded runs of an evaluation, newest first (FDW-9867).
/// </summary>
[ExcludeFromCodeCoverage]
public class ListEvaluationRunsEndpoint : ListEvaluationRunsEndpointBase
{
    /// <inheritdoc />
    public ListEvaluationRunsEndpoint(IDataGatewayProvider dataGateways, ILogger<ListEvaluationRunsEndpoint> logger)
        : base(logger, dataGateways)
    {
    }
}
