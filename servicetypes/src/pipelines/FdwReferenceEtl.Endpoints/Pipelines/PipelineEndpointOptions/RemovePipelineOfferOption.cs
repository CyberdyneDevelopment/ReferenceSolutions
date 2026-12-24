using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

/// <summary>The RemovePipelineOffer endpoint.</summary>
[WebMcpTool("remove_pipeline_offer", "Remove an offer of a pipeline.")]
[TypeOption(typeof(PipelineEndpoints), "RemovePipelineOffer")]
public class RemovePipelineOfferOption : PipelineEndpointBase<RemovePipelineOfferEndpoint>
{
}
