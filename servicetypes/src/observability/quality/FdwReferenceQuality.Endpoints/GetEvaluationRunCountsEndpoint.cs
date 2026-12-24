using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Quality.Checks;
using Fdw.Services.Quality.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceQuality.Endpoints;

/// <summary>
/// Concrete endpoint that counts how the checks of data sets stand (FDW-9867).
/// </summary>
[ExcludeFromCodeCoverage]
public class GetEvaluationRunCountsEndpoint : GetEvaluationRunCountsEndpointBase
{
    /// <inheritdoc />
    public GetEvaluationRunCountsEndpoint(IQualityChecks checks, IDataGatewayProvider dataGateways, ILogger<GetEvaluationRunCountsEndpoint> logger)
        : base(logger, checks, dataGateways)
    {
    }
}
