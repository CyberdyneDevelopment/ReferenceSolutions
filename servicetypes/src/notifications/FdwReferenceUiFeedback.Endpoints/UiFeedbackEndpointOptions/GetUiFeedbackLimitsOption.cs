using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceMessages.Endpoints.UiFeedbackEndpointOptions;

/// <summary>The GetUiFeedbackLimits endpoint (FDW-7058).</summary>
[WebMcpTool("get_ui_feedback_limits", "Get the UI feedback limits this host is configured with.", ReadOnly = true)]
[TypeOption(typeof(UiFeedbackEndpoints), "GetUiFeedbackLimits")]
public class GetUiFeedbackLimitsOption : UiFeedbackEndpointBase<GetUiFeedbackLimitsEndpoint>
{
}
