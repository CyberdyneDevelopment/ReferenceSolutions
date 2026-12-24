using Fdw.Operations;
using Fdw.Operations.Endpoints.Evaluations;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEvaluations.Endpoints;

/// <summary>
/// Detaches an evaluation from a subject.
/// </summary>
public sealed class DetachEvaluationEndpoint : DetachEvaluationEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DetachEvaluationEndpoint"/> class.
    /// </summary>
    /// <param name="links">The evaluation links.</param>
    /// <param name="evaluations">The stored evaluations.</param>
    /// <param name="logger">The logger.</param>
    public DetachEvaluationEndpoint(IEvaluationLinks links, IEvaluationConfigurationProvider evaluations, ILogger<DetachEvaluationEndpointBase>? logger)
        : base(links, evaluations, logger) { }
}
