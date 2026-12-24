using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

/// <summary>The AddPipelineIntendedFlow endpoint.</summary>
[WebMcpTool("add_pipeline_intended_flow", "State what an abstract pipeline will read or write.")]
[TypeOption(typeof(PipelineEndpoints), "AddPipelineIntendedFlow")]
public class AddPipelineIntendedFlowOption : PipelineEndpointBase<AddPipelineIntendedFlowEndpoint>
{
}
