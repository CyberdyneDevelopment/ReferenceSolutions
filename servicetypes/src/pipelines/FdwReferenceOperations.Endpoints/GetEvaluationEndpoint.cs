using Fdw.Operations;
using Fdw.Operations.Endpoints.Evaluations;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEvaluations.Endpoints;

/// <summary>
/// Reads one evaluation with its rules.
/// </summary>
public sealed class GetEvaluationEndpoint : GetEvaluationEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GetEvaluationEndpoint"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="evaluations">The evaluations.</param>
    public GetEvaluationEndpoint(ILogger<GetEvaluationEndpointBase> logger, IEvaluationConfigurationProvider evaluations)
        : base(logger, evaluations) { }
}
