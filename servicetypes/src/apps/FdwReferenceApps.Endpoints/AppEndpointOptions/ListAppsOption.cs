using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The ListApps endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_apps", "List the apps the caller can see, each with its type and its services in order.", ReadOnly = true)]
[TypeOption(typeof(AppEndpoints), "ListApps")]
public class ListAppsOption : AppEndpointBase<ListAppsEndpoint>
{
}
