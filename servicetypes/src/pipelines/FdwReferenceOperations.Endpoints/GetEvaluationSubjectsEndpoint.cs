using Fdw.Operations;
using Fdw.Operations.Endpoints.Evaluations;
using Fdw.Operations.Evaluations;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEvaluations.Endpoints;

/// <summary>
/// Lists the subjects an evaluation is attached to (FDW-9867).
/// </summary>
public sealed class GetEvaluationSubjectsEndpoint : GetEvaluationSubjectsEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GetEvaluationSubjectsEndpoint"/> class.
    /// </summary>
    /// <param name="evaluations">The evaluations.</param>
    /// <param name="links">What they are attached to.</param>
    /// <param name="logger">The logger.</param>
    public GetEvaluationSubjectsEndpoint(IEvaluationConfigurationProvider evaluations, IEvaluationLinks links, ILogger<GetEvaluationSubjectsEndpointBase>? logger)
        : base(evaluations, links, logger) { }
}
