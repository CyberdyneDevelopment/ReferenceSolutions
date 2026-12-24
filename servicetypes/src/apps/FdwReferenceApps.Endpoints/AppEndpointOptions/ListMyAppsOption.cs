using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The ListMyApps endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_my_apps", "List the apps the signed-in person has.", ReadOnly = true)]
[TypeOption(typeof(AppEndpoints), "ListMyApps")]
public class ListMyAppsOption : AppEndpointBase<ListMyAppsEndpoint>
{
}
