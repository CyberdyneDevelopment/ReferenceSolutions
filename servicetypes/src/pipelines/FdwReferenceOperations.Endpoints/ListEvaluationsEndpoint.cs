using Fdw.Operations;
using Fdw.Operations.Endpoints.Evaluations;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEvaluations.Endpoints;

/// <summary>
/// Lists the evaluations, one page at a time.
/// </summary>
public sealed class ListEvaluationsEndpoint : ListEvaluationsEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ListEvaluationsEndpoint"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="evaluations">The evaluations.</param>
    public ListEvaluationsEndpoint(ILogger<ListEvaluationsEndpointBase> logger, IEvaluationConfigurationProvider evaluations)
        : base(logger, evaluations) { }
}
