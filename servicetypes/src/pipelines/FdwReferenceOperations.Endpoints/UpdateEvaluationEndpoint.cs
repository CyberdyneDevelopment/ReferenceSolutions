using Fdw.Operations;
using Fdw.Operations.Abstractions.Policies;
using Fdw.Operations.Endpoints.Evaluations;
using Fdw.Operations.Evaluations;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEvaluations.Endpoints;

/// <summary>
/// Replaces an evaluation and its rules.
/// </summary>
public sealed class UpdateEvaluationEndpoint : UpdateEvaluationEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateEvaluationEndpoint"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="evaluations">The evaluations.</param>
    /// <param name="policies">The policies the rules refer to, checked before the save.</param>
    /// <param name="evaluators">Builds the evaluator of the configuration through its type's factory, checked before the save.</param>
    public UpdateEvaluationEndpoint(
        ILogger<UpdateEvaluationEndpointBase> logger, IEvaluationConfigurationProvider evaluations, IPolicies policies, IEvaluationServiceProvider evaluators)
        : base(logger, evaluations, policies, evaluators) { }
}
