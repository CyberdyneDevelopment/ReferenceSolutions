using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Quality.Checks;
using Fdw.Services.Quality.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceQuality.Endpoints;

/// <summary>
/// Concrete endpoint that runs one evaluation on each data set it is attached to (FDW-9867).
/// </summary>
[ExcludeFromCodeCoverage]
public class RunEvaluationEndpoint : RunEvaluationEndpointBase
{
    /// <inheritdoc />
    public RunEvaluationEndpoint(IQualityChecks checks, IDataGatewayProvider dataGateways, ILogger<RunEvaluationEndpoint> logger)
        : base(logger, checks, dataGateways)
    {
    }
}
