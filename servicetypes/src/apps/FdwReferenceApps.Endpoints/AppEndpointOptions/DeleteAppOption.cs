using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The DeleteApp endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("delete_app", "Delete an app. Its services stay.")]
[TypeOption(typeof(AppEndpoints), "DeleteApp")]
public class DeleteAppOption : AppEndpointBase<DeleteAppEndpoint>
{
}
