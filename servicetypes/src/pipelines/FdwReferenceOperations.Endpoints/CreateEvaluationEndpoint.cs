using Fdw.Operations;
using Fdw.Operations.Abstractions.Policies;
using Fdw.Operations.Endpoints.Evaluations;
using Fdw.Operations.Evaluations;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEvaluations.Endpoints;

/// <summary>
/// Creates an evaluation with its rules.
/// </summary>
public sealed class CreateEvaluationEndpoint : CreateEvaluationEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateEvaluationEndpoint"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="evaluations">The evaluations.</param>
    /// <param name="policies">The policies the rules refer to, checked before the save.</param>
    /// <param name="evaluators">Builds the evaluator of the configuration through its type's factory, checked before the save.</param>
    public CreateEvaluationEndpoint(
        ILogger<CreateEvaluationEndpointBase> logger, IEvaluationConfigurationProvider evaluations, IPolicies policies, IEvaluationServiceProvider evaluators)
        : base(logger, evaluations, policies, evaluators) { }
}
