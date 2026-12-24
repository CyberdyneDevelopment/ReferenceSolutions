using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

/// <summary>The RemovePipelineIntendedFlow endpoint.</summary>
[WebMcpTool("remove_pipeline_intended_flow", "Remove an intended flow of an abstract pipeline.")]
[TypeOption(typeof(PipelineEndpoints), "RemovePipelineIntendedFlow")]
public class RemovePipelineIntendedFlowOption : PipelineEndpointBase<RemovePipelineIntendedFlowEndpoint>
{
}
