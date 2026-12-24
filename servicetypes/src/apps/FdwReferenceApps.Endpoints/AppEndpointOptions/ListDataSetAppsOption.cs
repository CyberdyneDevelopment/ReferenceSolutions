using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The ListDataSetApps endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_data_set_apps", "List the apps a data set is in.")]
[TypeOption(typeof(AppEndpoints), "ListDataSetApps")]
public class ListDataSetAppsOption : AppEndpointBase<ListDataSetAppsEndpoint>
{
}
