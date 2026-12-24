using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

/// <summary>The FollowPipelineRun endpoint.</summary>
[WebMcpTool("follow_pipeline_run", "The pieces of a run after the sequence last received: each text a step wrote, each step's start and end, each step skipped.")]
[TypeOption(typeof(PipelineEndpoints), "FollowPipelineRun")]
public class FollowPipelineRunOption : PipelineEndpointBase<FollowPipelineRunEndpoint>
{
}
