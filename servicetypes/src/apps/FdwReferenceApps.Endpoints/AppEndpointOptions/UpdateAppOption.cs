using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The UpdateApp endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("update_app", "Change an app's slug, display name or services.")]
[TypeOption(typeof(AppEndpoints), "UpdateApp")]
public class UpdateAppOption : AppEndpointBase<UpdateAppEndpoint>
{
}
