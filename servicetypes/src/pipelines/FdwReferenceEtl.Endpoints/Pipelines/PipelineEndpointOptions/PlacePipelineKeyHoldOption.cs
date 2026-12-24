using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

/// <summary>The PlacePipelineKeyHold endpoint.</summary>
[WebMcpTool("place_pipeline_key_hold", "Place a hold on a key (stops its waiting runs).")]
[TypeOption(typeof(PipelineEndpoints), "PlacePipelineKeyHold")]
public class PlacePipelineKeyHoldOption : PipelineEndpointBase<PlacePipelineKeyHoldEndpoint>
{
}
