using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The SetPipelineApp endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("set_pipeline_app", "Put a pipeline in an app, or take it out of one.")]
[TypeOption(typeof(AppEndpoints), "SetPipelineApp")]
public class SetPipelineAppOption : AppEndpointBase<SetPipelineAppEndpoint>
{
}
