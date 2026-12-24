using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The ListAppTypes endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_app_types", "List the app types with the services each offers.", ReadOnly = true)]
[TypeOption(typeof(AppEndpoints), "ListAppTypes")]
public class ListAppTypesOption : AppEndpointBase<ListAppTypesEndpoint>
{
}
