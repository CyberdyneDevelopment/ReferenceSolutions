using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The ListPipelineApps endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_pipeline_apps", "List the apps a pipeline is in.")]
[TypeOption(typeof(AppEndpoints), "ListPipelineApps")]
public class ListPipelineAppsOption : AppEndpointBase<ListPipelineAppsEndpoint>
{
}
