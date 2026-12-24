using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Quality.Checks;
using Fdw.Services.Quality.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceQuality.Endpoints;

/// <summary>
/// Concrete endpoint that runs the evaluations of a data set (FDW-9867).
/// </summary>
[ExcludeFromCodeCoverage]
public class RunSubjectEvaluationsEndpoint : RunSubjectEvaluationsEndpointBase
{
    /// <inheritdoc />
    public RunSubjectEvaluationsEndpoint(IQualityChecks checks, IDataGatewayProvider dataGateways, ILogger<RunSubjectEvaluationsEndpoint> logger)
        : base(logger, checks, dataGateways)
    {
    }
}
