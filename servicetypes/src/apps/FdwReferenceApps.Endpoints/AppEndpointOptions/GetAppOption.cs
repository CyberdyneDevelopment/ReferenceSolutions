using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The GetApp endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("get_app", "Get an app by its name or its slug.", ReadOnly = true)]
[TypeOption(typeof(AppEndpoints), "GetApp")]
public class GetAppOption : AppEndpointBase<GetAppEndpoint>
{
}
