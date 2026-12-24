using Fdw.Operations;
using Fdw.Operations.Endpoints.Evaluations;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEvaluations.Endpoints;

/// <summary>
/// Turns an evaluation on or off without restating its configuration.
/// </summary>
public sealed class SetEvaluationEnabledEndpoint : SetEvaluationEnabledEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetEvaluationEnabledEndpoint"/> class.
    /// </summary>
    /// <param name="evaluations">The evaluations.</param>
    /// <param name="logger">The logger.</param>
    public SetEvaluationEnabledEndpoint(IEvaluationConfigurationProvider evaluations, ILogger<SetEvaluationEnabledEndpointBase>? logger)
        : base(evaluations, logger) { }
}
