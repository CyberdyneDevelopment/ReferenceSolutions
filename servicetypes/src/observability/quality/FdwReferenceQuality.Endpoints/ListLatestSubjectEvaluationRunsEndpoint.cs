using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Quality.Checks;
using Fdw.Services.Quality.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceQuality.Endpoints;

/// <summary>
/// Concrete endpoint that lists the latest recorded run of each of a data set's evaluations (FDW-9867).
/// </summary>
[ExcludeFromCodeCoverage]
public class ListLatestSubjectEvaluationRunsEndpoint : ListLatestSubjectEvaluationRunsEndpointBase
{
    /// <inheritdoc />
    public ListLatestSubjectEvaluationRunsEndpoint(IQualityChecks checks, IDataGatewayProvider dataGateways, ILogger<ListLatestSubjectEvaluationRunsEndpoint> logger)
        : base(logger, checks, dataGateways)
    {
    }
}
