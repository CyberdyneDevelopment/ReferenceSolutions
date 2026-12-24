using Fdw.Operations;
using Fdw.Operations.Endpoints.Evaluations;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEvaluations.Endpoints;

/// <summary>
/// Deletes an evaluation.
/// </summary>
public sealed class DeleteEvaluationEndpoint : DeleteEvaluationEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteEvaluationEndpoint"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="evaluations">The evaluations.</param>
    public DeleteEvaluationEndpoint(ILogger<DeleteEvaluationEndpointBase> logger, IEvaluationConfigurationProvider evaluations)
        : base(logger, evaluations) { }
}
