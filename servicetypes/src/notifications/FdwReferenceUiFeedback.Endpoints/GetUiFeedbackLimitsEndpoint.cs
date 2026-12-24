using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Messaging;
using Fdw.Services.Messaging.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceMessages.Endpoints;

/// <summary>
/// Reads the limits a UI comment is held to, as this host configured them (GET /ui-feedback/limits, FDW-7058).
/// </summary>
[ExcludeFromCodeCoverage]
public class GetUiFeedbackLimitsEndpoint : GetUiFeedbackLimitsEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GetUiFeedbackLimitsEndpoint"/> class.
    /// </summary>
    public GetUiFeedbackLimitsEndpoint(IUiFeedbackService feedback, ILogger<GetUiFeedbackLimitsEndpoint> logger)
        : base(feedback, logger)
    {
    }

    /// <inheritdoc/>
    protected override void ConfigureEndpoint()
    {
        Tags("UiFeedback");
    }
}
