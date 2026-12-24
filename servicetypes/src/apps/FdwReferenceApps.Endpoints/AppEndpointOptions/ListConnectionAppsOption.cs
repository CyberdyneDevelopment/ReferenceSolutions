using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The ListConnectionApps endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_connection_apps", "List the apps a connection is in.")]
[TypeOption(typeof(AppEndpoints), "ListConnectionApps")]
public class ListConnectionAppsOption : AppEndpointBase<ListConnectionAppsEndpoint>
{
}
