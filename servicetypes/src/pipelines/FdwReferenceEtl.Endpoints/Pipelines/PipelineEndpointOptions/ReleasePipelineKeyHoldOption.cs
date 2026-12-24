using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

/// <summary>The ReleasePipelineKeyHold endpoint.</summary>
[WebMcpTool("release_pipeline_key_hold", "Release the hold on a key.")]
[TypeOption(typeof(PipelineEndpoints), "ReleasePipelineKeyHold")]
public class ReleasePipelineKeyHoldOption : PipelineEndpointBase<ReleasePipelineKeyHoldEndpoint>
{
}
