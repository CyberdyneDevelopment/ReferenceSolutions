using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

/// <summary>The AddPipelineOffer endpoint.</summary>
[WebMcpTool("add_pipeline_offer", "Offer a pipeline to the whole tenant, to a person or to a role.")]
[TypeOption(typeof(PipelineEndpoints), "AddPipelineOffer")]
public class AddPipelineOfferOption : PipelineEndpointBase<AddPipelineOfferEndpoint>
{
}
