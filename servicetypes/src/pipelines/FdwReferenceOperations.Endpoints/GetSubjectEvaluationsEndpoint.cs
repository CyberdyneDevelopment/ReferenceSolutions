using Fdw.Operations;
using Fdw.Operations.Endpoints.Evaluations;
using Fdw.Operations.Evaluations;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEvaluations.Endpoints;

/// <summary>
/// Lists the evaluations attached to a subject, each with its last judgment there.
/// </summary>
public sealed class GetSubjectEvaluationsEndpoint : GetSubjectEvaluationsEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GetSubjectEvaluationsEndpoint"/> class.
    /// </summary>
    /// <param name="links">The evaluation links.</param>
    /// <param name="judgments">The last judgment of each evaluation on a subject.</param>
    /// <param name="logger">The logger.</param>
    public GetSubjectEvaluationsEndpoint(IEvaluationLinks links, IEvaluationLastJudgments judgments, ILogger<GetSubjectEvaluationsEndpointBase>? logger)
        : base(links, judgments, logger) { }
}
