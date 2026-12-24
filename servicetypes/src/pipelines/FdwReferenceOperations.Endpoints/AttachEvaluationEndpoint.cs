using Fdw.Operations;
using Fdw.Operations.Endpoints.Evaluations;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEvaluations.Endpoints;

/// <summary>
/// Attaches an evaluation to a subject.
/// </summary>
public sealed class AttachEvaluationEndpoint : AttachEvaluationEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AttachEvaluationEndpoint"/> class.
    /// </summary>
    /// <param name="links">The evaluation links.</param>
    /// <param name="evaluations">The stored evaluations.</param>
    /// <param name="logger">The logger.</param>
    public AttachEvaluationEndpoint(IEvaluationLinks links, IEvaluationConfigurationProvider evaluations, ILogger<AttachEvaluationEndpointBase>? logger)
        : base(links, evaluations, logger) { }
}
